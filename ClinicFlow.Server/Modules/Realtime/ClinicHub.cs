using System.Security.Claims;
using ClinicFlow.Server.Common.Data;
using ClinicFlow.Server.Common.Security;
using ClinicFlow.Server.Modules.Identity.Domain;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace ClinicFlow.Server.Modules.Realtime;

public static class RealtimeGroups
{
    public const string PublicPulse = "clinic:pulse";
    public const string Admin = "role:admin";
    public static string User(Guid userId) => $"user:{userId:N}";
    public static string Doctor(Guid doctorId) => $"doctor:{doctorId:N}";
}

public sealed class ClinicHub(AppDbContext db) : Hub
{
    public override async Task OnConnectedAsync()
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, RealtimeGroups.PublicPulse);

        var principal = Context.User;
        if (principal?.Identity?.IsAuthenticated == true &&
            Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, RealtimeGroups.User(userId));

            if (principal.IsInRole(ClinicRoles.Admin))
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, RealtimeGroups.Admin);
            }
            else if (principal.IsInRole(ClinicRoles.Doctor))
            {
                var isShared = DoctorPortalAccess.IsSharedPortalUser(principal);
                var sharedEmails = SeedData.SharedPortalDoctorEmails
                    .Select(e => e.ToLowerInvariant())
                    .ToArray();

                var doctorIds = isShared
                    ? await (from d in db.Doctors.AsNoTracking()
                             join u in db.Users.AsNoTracking() on d.UserId equals u.Id
                             where d.UserId == userId || sharedEmails.Contains(u.Email)
                             select d.Id).ToListAsync()
                    : await db.Doctors.AsNoTracking()
                        .Where(d => d.UserId == userId)
                        .Select(d => d.Id)
                        .ToListAsync();

                foreach (var doctorId in doctorIds)
                {
                    await Groups.AddToGroupAsync(Context.ConnectionId, RealtimeGroups.Doctor(doctorId));
                }
            }
        }

        await base.OnConnectedAsync();
    }

    public Task Ready() => Task.CompletedTask;
}
