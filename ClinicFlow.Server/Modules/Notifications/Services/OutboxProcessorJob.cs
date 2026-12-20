using System.Text.Json;
using ClinicFlow.Server.Common.Data;
using ClinicFlow.Server.Modules.Notifications.Domain;
using ClinicFlow.Server.Modules.Realtime;
using Hangfire;
using Microsoft.EntityFrameworkCore;

namespace ClinicFlow.Server.Modules.Notifications.Services;

public sealed class OutboxProcessorJob(
    AppDbContext db,
    IClinicRealtimeNotifier realtime,
    ILogger<OutboxProcessorJob> logger)
{
    private sealed record NotificationPayload(Guid UserId, string Title, string TitleAr, string Body, string BodyAr);

    [DisableConcurrentExecution(timeoutInSeconds: 60)]
    public async Task ProcessPendingAsync(CancellationToken ct = default)
    {
        var pending = await db.OutboxMessages
            .Where(m => m.ProcessedAtUtc == null && m.RetryCount < 5)
            .OrderBy(m => m.OccurredAtUtc)
            .Take(100)
            .ToListAsync(ct);

        if (pending.Count == 0) return;

        var parsed = new List<(OutboxMessage Message, NotificationPayload? Payload)>(pending.Count);
        var candidateUserIds = new HashSet<Guid>();

        foreach (var msg in pending)
        {
            try
            {
                var payload = JsonSerializer.Deserialize<NotificationPayload>(msg.PayloadJson);
                parsed.Add((msg, payload));
                if (payload is not null && payload.UserId != Guid.Empty)
                {
                    candidateUserIds.Add(payload.UserId);
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to deserialize OutboxMessage {MessageId}", msg.Id);
                msg.RecordFailure(ex.Message);
            }
        }

        var existingUserIds = candidateUserIds.Count == 0
            ? new HashSet<Guid>()
            : (await db.Users.AsNoTracking()
                .Where(u => candidateUserIds.Contains(u.Id))
                .Select(u => u.Id)
                .ToListAsync(ct))
                .ToHashSet();

        var notifiedTargets = new List<(Guid UserId, string EventType)>();
        foreach (var (msg, payload) in parsed)
        {
            if (payload is not null && payload.UserId != Guid.Empty)
            {
                if (!existingUserIds.Contains(payload.UserId))
                {
                    logger.LogInformation("Skipping OutboxMessage {MessageId} because target user {UserId} no longer exists.", msg.Id, payload.UserId);
                    msg.MarkProcessed();
                    continue;
                }

                db.Notifications.Add(Notification.Create(
                    payload.UserId,
                    msg.EventType,
                    payload.Title,
                    payload.TitleAr,
                    payload.Body,
                    payload.BodyAr));
                notifiedTargets.Add((payload.UserId, msg.EventType));
            }
            msg.MarkProcessed();
        }

        try
        {
            await db.SaveChangesAsync(ct);
            foreach (var (uid, eventType) in notifiedTargets.Distinct())
            {
                await realtime.NotifyNotificationAsync(uid, eventType, ct);
            }
        }
        catch (DbUpdateException ex)
        {
            logger.LogWarning(ex, "Batch outbox save failed; falling back to per-message processing to isolate poison pills.");
            db.ChangeTracker.Clear();

            foreach (var original in pending)
            {
                var row = await db.OutboxMessages.FirstOrDefaultAsync(m => m.Id == original.Id, ct);
                if (row is null || row.ProcessedAtUtc is not null) continue;
                try
                {
                    var payload = JsonSerializer.Deserialize<NotificationPayload>(row.PayloadJson);
                    if (payload is not null && payload.UserId != Guid.Empty)
                    {
                        var exists = await db.Users.AsNoTracking().AnyAsync(u => u.Id == payload.UserId, ct);
                        if (exists)
                        {
                            db.Notifications.Add(Notification.Create(
                                payload.UserId, row.EventType, payload.Title, payload.TitleAr, payload.Body, payload.BodyAr));
                        }
                    }
                    row.MarkProcessed();
                    await db.SaveChangesAsync(ct);
                    if (payload is not null && payload.UserId != Guid.Empty)
                    {
                        await realtime.NotifyNotificationAsync(payload.UserId, row.EventType, ct);
                    }
                }
                catch (Exception rowEx)
                {
                    logger.LogWarning(rowEx, "OutboxMessage {MessageId} failed (retry {Retry}).", row.Id, row.RetryCount + 1);
                    db.ChangeTracker.Clear();
                    var failedRow = await db.OutboxMessages.FirstOrDefaultAsync(m => m.Id == original.Id, ct);
                    if (failedRow is not null)
                    {
                        failedRow.RecordFailure(rowEx.Message);
                        await db.SaveChangesAsync(ct);
                    }
                }
            }
        }
    }
}
