using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using ClinicFlow.Server.Modules.Identity.Domain;
using Microsoft.IdentityModel.Tokens;

namespace ClinicFlow.Server.Modules.Identity.Services;

public sealed class TokenService(IConfiguration configuration, IHostEnvironment env)
{
    public const string AccessCookieName = "cf_access_token";
    public const string RefreshCookieName = "cf_refresh_token";

    private readonly string _issuer = configuration["Jwt:Issuer"] ?? "ClinicFlow";
    private readonly string _audience = configuration["Jwt:Audience"] ?? "ClinicFlow.Clients";
    private readonly string _signingKey = configuration["Jwt:SigningKey"]
        ?? throw new InvalidOperationException("Jwt:SigningKey is missing.");
    private readonly int _accessMinutes = configuration.GetValue("Jwt:AccessTokenMinutes", 15);
    private readonly int _refreshDays = configuration.GetValue("Jwt:RefreshTokenDays", 14);
    private readonly bool _requireSecureCookies = configuration.GetValue(
        "Auth:RequireSecureCookies",
        !env.IsDevelopment() && !env.IsEnvironment("Testing"));
    private readonly SameSiteMode _cookieSameSite = ParseSameSite(configuration["Auth:CookieSameSite"]);

    private static SameSiteMode ParseSameSite(string? raw) =>
        Enum.TryParse<SameSiteMode>(raw, ignoreCase: true, out var mode) && mode != SameSiteMode.Unspecified
            ? mode
            : SameSiteMode.Lax;

    public (string Token, DateTimeOffset ExpiresAtUtc) CreateAccessToken(User user)
    {
        var expiresAt = DateTimeOffset.UtcNow.AddMinutes(_accessMinutes);
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_signingKey));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, user.Email),
            new Claim(ClaimTypes.Name, user.FullName),
            new Claim(ClaimTypes.Role, user.Role)
        };

        var jwt = new JwtSecurityToken(
            issuer: _issuer,
            audience: _audience,
            claims: claims,
            expires: expiresAt.UtcDateTime,
            signingCredentials: creds);

        return (new JwtSecurityTokenHandler().WriteToken(jwt), expiresAt);
    }

    public (string PlainToken, string TokenHash, DateTimeOffset ExpiresAtUtc) CreateRefreshToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(48);
        var plain = Convert.ToBase64String(bytes);
        return (plain, HashToken(plain), DateTimeOffset.UtcNow.AddDays(_refreshDays));
    }

    public static string HashToken(string plainToken)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(plainToken));
        return Convert.ToHexString(hash);
    }

    public static bool IsMobileClient(HttpRequest request) =>
        string.Equals(request.Headers["X-Client-Type"].FirstOrDefault(), "mobile", StringComparison.OrdinalIgnoreCase);

    public void AppendAuthCookies(
        HttpResponse response,
        HttpRequest request,
        string accessToken,
        DateTimeOffset accessExpiresAtUtc,
        string refreshToken,
        DateTimeOffset refreshExpiresAtUtc)
    {
        var secure = _cookieSameSite == SameSiteMode.None || _requireSecureCookies || request.IsHttps;
        response.Cookies.Append(AccessCookieName, accessToken, new CookieOptions
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = _cookieSameSite,
            Expires = accessExpiresAtUtc,
            Path = "/"
        });
        response.Cookies.Append(RefreshCookieName, refreshToken, new CookieOptions
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = _cookieSameSite,
            Expires = refreshExpiresAtUtc,
            Path = "/api/auth"
        });
    }

    public void ClearAuthCookies(HttpResponse response, HttpRequest request)
    {
        var secure = _cookieSameSite == SameSiteMode.None || _requireSecureCookies || request.IsHttps;
        response.Cookies.Delete(AccessCookieName, new CookieOptions
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = _cookieSameSite,
            Path = "/"
        });
        response.Cookies.Delete(RefreshCookieName, new CookieOptions
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = _cookieSameSite,
            Path = "/api/auth"
        });
    }
}
