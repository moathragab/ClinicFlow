namespace ClinicFlow.Server.Modules.Identity.Contracts;

public sealed record RegisterRequest(string Email, string FullName, string Password);

public sealed record LoginRequest(string Email, string Password);

public sealed record GoogleLoginRequest(string IdToken);

public sealed record RefreshRequest(string? RefreshToken);

public sealed record GoogleConfigResponse(bool Enabled, string? ClientId);

public sealed record AuthUserResponse(Guid Id, string Email, string FullName, string Role);

public sealed record MobileAuthResponse(
    Guid Id,
    string Email,
    string FullName,
    string Role,
    string AccessToken,
    string RefreshToken,
    DateTimeOffset AccessExpiresAtUtc);
