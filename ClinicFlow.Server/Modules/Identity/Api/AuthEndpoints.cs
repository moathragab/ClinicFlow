using System.Security.Claims;
using ClinicFlow.Server.Common.Data;
using ClinicFlow.Server.Common.Validation;
using ClinicFlow.Server.Modules.Identity.Contracts;
using ClinicFlow.Server.Modules.Identity.Domain;
using ClinicFlow.Server.Modules.Identity.Services;
using Google.Apis.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ClinicFlow.Server.Modules.Identity.Api;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").WithTags("Identity");

        group.MapGet("/google-config", GetGoogleConfig);
        group.MapPost("/register", Register).AddEndpointFilter<ValidationFilter<RegisterRequest>>().RequireRateLimiting("auth");
        group.MapPost("/login", Login).AddEndpointFilter<ValidationFilter<LoginRequest>>().RequireRateLimiting("auth");
        group.MapPost("/google", GoogleLogin).AddEndpointFilter<ValidationFilter<GoogleLoginRequest>>().RequireRateLimiting("auth");
        group.MapPost("/refresh", Refresh).RequireRateLimiting("auth");
        group.MapPost("/logout", Logout).RequireRateLimiting("auth");
        group.MapGet("/me", Me).RequireAuthorization();

        return app;
    }

    private static IResult GetGoogleConfig(IConfiguration configuration)
    {
        var clientId = ResolveGoogleClientId(configuration);
        var enabled = !string.IsNullOrWhiteSpace(clientId);
        return Results.Ok(new GoogleConfigResponse(enabled, enabled ? clientId : null));
    }

    private static async Task<IResult> Register(
        RegisterRequest request,
        AppDbContext db,
        IPasswordHasher<User> hasher,
        TokenService tokenService,
        HttpContext httpContext,
        CancellationToken ct)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Email == normalizedEmail, ct))
        {
            return Results.Conflict(new { detail = "An account with this email already exists." });
        }

        var user = User.Create(normalizedEmail, request.FullName, ClinicRoles.Patient);
        var hash = hasher.HashPassword(user, request.Password);
        user = User.Create(normalizedEmail, request.FullName, ClinicRoles.Patient, hash);

        db.Users.Add(user);
        try
        {
            return await IssueTokensAndRespondAsync(user, db, tokenService, httpContext, ct, created: true);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Results.Conflict(new { detail = "An account with this email already exists." });
        }
    }

    private static async Task<IResult> Login(
        LoginRequest request,
        AppDbContext db,
        IPasswordHasher<User> hasher,
        TokenService tokenService,
        HttpContext httpContext,
        CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email, ct);
        if (user is null || !user.IsActive || string.IsNullOrEmpty(user.PasswordHash))
        {
            return Results.Unauthorized();
        }

        var verify = hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (verify == PasswordVerificationResult.Failed)
        {
            return Results.Unauthorized();
        }

        if (verify == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.UpdatePasswordHash(hasher.HashPassword(user, request.Password));
        }

        return await IssueTokensAndRespondAsync(user, db, tokenService, httpContext, ct);
    }

    private static async Task<IResult> GoogleLogin(
        GoogleLoginRequest request,
        AppDbContext db,
        TokenService tokenService,
        IConfiguration configuration,
        HttpContext httpContext,
        CancellationToken ct)
    {
        var clientId = ResolveGoogleClientId(configuration);
        if (string.IsNullOrWhiteSpace(clientId))
        {
            return Results.BadRequest(new { detail = "Google Sign-In is not configured." });
        }

        GoogleJsonWebSignature.Payload payload;
        try
        {
            payload = await GoogleJsonWebSignature.ValidateAsync(request.IdToken, new GoogleJsonWebSignature.ValidationSettings
            {
                Audience = [clientId]
            });
        }
        catch
        {
            return Results.Unauthorized();
        }

        if (!payload.EmailVerified || string.IsNullOrWhiteSpace(payload.Email) || string.IsNullOrWhiteSpace(payload.Subject))
        {
            return Results.Unauthorized();
        }

        var email = payload.Email.Trim().ToLowerInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email, ct);
        if (user is null)
        {
            user = User.Create(email, payload.Name ?? email, ClinicRoles.Patient, googleSubjectId: payload.Subject);
            db.Users.Add(user);
        }
        else
        {
            if (!user.IsActive)
            {
                return Results.Unauthorized();
            }

            if (!string.IsNullOrWhiteSpace(user.GoogleSubjectId) &&
                !string.Equals(user.GoogleSubjectId, payload.Subject, StringComparison.Ordinal))
            {
                return Results.Unauthorized();
            }

            user.LinkGoogle(payload.Subject);
        }

        return await IssueTokensAndRespondAsync(user, db, tokenService, httpContext, ct);
    }

    private static async Task<IResult> Refresh(
        RefreshRequest? body,
        AppDbContext db,
        TokenService tokenService,
        HttpContext httpContext,
        CancellationToken ct)
    {
        var fromBody = !string.IsNullOrWhiteSpace(body?.RefreshToken);
        var plainRefresh = fromBody
            ? body!.RefreshToken
            : httpContext.Request.Cookies[TokenService.RefreshCookieName];

        if (string.IsNullOrWhiteSpace(plainRefresh))
        {
            return Results.Unauthorized();
        }

        var hash = TokenService.HashToken(plainRefresh);
        var existing = await db.RefreshTokens.AsNoTracking()
            .Include(t => t.User)
            .FirstOrDefaultAsync(t => t.TokenHash == hash, ct);

        if (existing is null)
        {
            return Results.Unauthorized();
        }

        if (!existing.User.IsActive)
        {
            await db.RefreshTokens
                .Where(t => t.UserId == existing.UserId && t.RevokedAtUtc == null)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAtUtc, DateTimeOffset.UtcNow), ct);
            tokenService.ClearAuthCookies(httpContext.Response, httpContext.Request);
            return Results.Unauthorized();
        }

        // Reuse detection: ONLY when an already-revoked token is replayed, revoke all active sessions for that user
        if (existing.RevokedAtUtc is not null)
        {
            await db.RefreshTokens
                .Where(t => t.UserId == existing.UserId && t.RevokedAtUtc == null)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAtUtc, DateTimeOffset.UtcNow), ct);
            tokenService.ClearAuthCookies(httpContext.Response, httpContext.Request);
            return Results.Unauthorized();
        }

        // Naturally expired unrevoked token: reject without wiping active sessions on other devices
        if (existing.ExpiresAtUtc <= DateTimeOffset.UtcNow)
        {
            tokenService.ClearAuthCookies(httpContext.Response, httpContext.Request);
            return Results.Unauthorized();
        }

        var (newPlain, newHash, newExpires) = tokenService.CreateRefreshToken();
        var now = DateTimeOffset.UtcNow;

        // Atomic rotation guard against concurrent refresh replay
        var revokedRows = await db.RefreshTokens
            .Where(t => t.Id == existing.Id && t.RevokedAtUtc == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.RevokedAtUtc, now)
                .SetProperty(t => t.ReplacedByTokenHash, newHash), ct);

        if (revokedRows == 0)
        {
            return Results.Unauthorized();
        }

        db.RefreshTokens.Add(RefreshToken.Create(existing.UserId, newHash, newExpires));
        var (accessToken, accessExpires) = tokenService.CreateAccessToken(existing.User);
        await db.SaveChangesAsync(ct);

        // Only return tokens in JSON body when refresh token was provided in body (never exfiltrate HttpOnly cookie)
        if (fromBody && TokenService.IsMobileClient(httpContext.Request))
        {
            return Results.Ok(new MobileAuthResponse(
                existing.User.Id, existing.User.Email, existing.User.FullName, existing.User.Role,
                accessToken, newPlain, accessExpires));
        }

        tokenService.AppendAuthCookies(httpContext.Response, httpContext.Request, accessToken, accessExpires, newPlain, newExpires);
        return Results.Ok(ToResponse(existing.User));
    }

    private static async Task<IResult> Logout(
        RefreshRequest? body,
        AppDbContext db,
        TokenService tokenService,
        HttpContext httpContext,
        CancellationToken ct)
    {
        var plainRefresh = !string.IsNullOrWhiteSpace(body?.RefreshToken)
            ? body.RefreshToken
            : httpContext.Request.Cookies[TokenService.RefreshCookieName];

        if (!string.IsNullOrWhiteSpace(plainRefresh))
        {
            var hash = TokenService.HashToken(plainRefresh);
            await db.RefreshTokens
                .Where(t => t.TokenHash == hash && t.RevokedAtUtc == null)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAtUtc, DateTimeOffset.UtcNow), ct);
        }

        tokenService.ClearAuthCookies(httpContext.Response, httpContext.Request);
        return Results.NoContent();
    }

    private static async Task<IResult> Me(
        ClaimsPrincipal principal,
        AppDbContext db,
        CancellationToken ct)
    {
        var sub = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(sub, out var userId))
        {
            return Results.Unauthorized();
        }

        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId && u.IsActive, ct);
        return user is null ? Results.Unauthorized() : Results.Ok(ToResponse(user));
    }

    private static async Task<IResult> IssueTokensAndRespondAsync(
        User user,
        AppDbContext db,
        TokenService tokenService,
        HttpContext httpContext,
        CancellationToken ct,
        bool created = false)
    {
        var (accessToken, accessExpires) = tokenService.CreateAccessToken(user);
        var (plainRefresh, refreshHash, refreshExpires) = tokenService.CreateRefreshToken();
        db.RefreshTokens.Add(RefreshToken.Create(user.Id, refreshHash, refreshExpires));
        await db.SaveChangesAsync(ct);

        if (TokenService.IsMobileClient(httpContext.Request))
        {
            var payload = new MobileAuthResponse(user.Id, user.Email, user.FullName, user.Role, accessToken, plainRefresh, accessExpires);
            return created ? Results.Created($"/api/auth/me", payload) : Results.Ok(payload);
        }

        tokenService.AppendAuthCookies(httpContext.Response, httpContext.Request, accessToken, accessExpires, plainRefresh, refreshExpires);
        var response = ToResponse(user);
        return created ? Results.Created($"/api/auth/me", response) : Results.Ok(response);
    }

    private static string? ResolveGoogleClientId(IConfiguration configuration) =>
        configuration["Google:ClientId"] is { Length: > 0 } cfg
            ? cfg
            : Environment.GetEnvironmentVariable("GOOGLE_CLIENT_ID");

    private static AuthUserResponse ToResponse(User u) => new(u.Id, u.Email, u.FullName, u.Role);
}
