using System.Security.Claims;
using ClinicFlow.Server.Common.Data;
using Microsoft.EntityFrameworkCore;

namespace ClinicFlow.Server.Modules.Notifications.Api;

public static class NotificationEndpoints
{
    public static IEndpointRouteBuilder MapNotificationEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/notifications").WithTags("Notifications").RequireAuthorization();

        group.MapGet("/my", GetMyNotifications);
        group.MapPatch("/{id:guid}/read", MarkAsRead);
        group.MapPost("/read-all", MarkAllAsRead);

        return app;
    }

    private static async Task<IResult> GetMyNotifications(
        ClaimsPrincipal principal,
        AppDbContext db,
        CancellationToken ct)
    {
        if (!TryGetUserId(principal, out var userId)) return Results.Unauthorized();

        var items = await db.Notifications.AsNoTracking()
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAtUtc)
            .Take(30)
            .Select(n => new
            {
                n.Id,
                n.EventType,
                n.Title,
                n.TitleAr,
                n.Body,
                n.BodyAr,
                n.IsRead,
                n.CreatedAtUtc
            })
            .ToListAsync(ct);

        return Results.Ok(items);
    }

    private static async Task<IResult> MarkAsRead(
        Guid id,
        ClaimsPrincipal principal,
        AppDbContext db,
        CancellationToken ct)
    {
        if (!TryGetUserId(principal, out var userId)) return Results.Unauthorized();

        var updated = await db.Notifications
            .Where(n => n.Id == id && n.UserId == userId)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true), ct);
        if (updated == 0) return Results.NotFound();

        return Results.NoContent();
    }

    private static async Task<IResult> MarkAllAsRead(
        ClaimsPrincipal principal,
        AppDbContext db,
        CancellationToken ct)
    {
        if (!TryGetUserId(principal, out var userId)) return Results.Unauthorized();

        await db.Notifications
            .Where(n => n.UserId == userId && !n.IsRead)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true), ct);
        return Results.NoContent();
    }

    private static bool TryGetUserId(ClaimsPrincipal principal, out Guid userId) =>
        Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
}
