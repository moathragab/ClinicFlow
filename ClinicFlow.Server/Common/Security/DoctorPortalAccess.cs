using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using ClinicFlow.Server.Common.Data;
using ClinicFlow.Server.Modules.Identity.Domain;

namespace ClinicFlow.Server.Common.Security;

public static class DoctorPortalAccess
{
    public static bool AllowSharedDemoPortal { get; set; } = true;

    public static string? GetEmail(ClaimsPrincipal principal) =>
        principal.FindFirstValue(ClaimTypes.Email)
        ?? principal.FindFirstValue(JwtRegisteredClaimNames.Email);

    public static bool IsSharedPortalUser(ClaimsPrincipal principal) =>
        AllowSharedDemoPortal &&
        principal.IsInRole(ClinicRoles.Doctor) &&
        string.Equals(GetEmail(principal), SeedData.SharedPortalDoctorEmail, StringComparison.OrdinalIgnoreCase);

    public static bool CanManageDoctor(ClaimsPrincipal principal, Guid? currentUserId, Guid doctorUserId, string? doctorOwnerEmail)
    {
        if (principal.IsInRole(ClinicRoles.Admin)) return true;
        if (!principal.IsInRole(ClinicRoles.Doctor) || currentUserId is null) return false;
        if (doctorUserId == currentUserId.Value) return true;

        return IsSharedPortalUser(principal) &&
               !string.IsNullOrWhiteSpace(doctorOwnerEmail) &&
               SeedData.SharedPortalDoctorEmails.Contains(doctorOwnerEmail);
    }
}
