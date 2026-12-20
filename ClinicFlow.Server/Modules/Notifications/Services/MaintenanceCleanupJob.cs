using ClinicFlow.Server.Common.Data;
using Hangfire;
using Microsoft.EntityFrameworkCore;

namespace ClinicFlow.Server.Modules.Notifications.Services;

public sealed class MaintenanceCleanupJob(AppDbContext db, ILogger<MaintenanceCleanupJob> logger)
{
    [DisableConcurrentExecution(timeoutInSeconds: 120)]
    public async Task PurgeExpiredRecordsAsync(CancellationToken ct = default)
    {
        var tokenCutoff = DateTimeOffset.UtcNow.AddDays(-30);
        var outboxCutoff = DateTimeOffset.UtcNow.AddDays(-14);

        var deletedTokens = await db.RefreshTokens
            .Where(t => (t.RevokedAtUtc != null && t.RevokedAtUtc < tokenCutoff) || t.ExpiresAtUtc < tokenCutoff)
            .ExecuteDeleteAsync(ct);

        var deletedOutbox = await db.OutboxMessages
            .Where(m => m.ProcessedAtUtc != null && m.ProcessedAtUtc < outboxCutoff)
            .ExecuteDeleteAsync(ct);

        if (deletedTokens > 0 || deletedOutbox > 0)
        {
            logger.LogInformation("Maintenance cleanup purged {Tokens} expired refresh tokens and {Outbox} processed outbox messages.",
                deletedTokens, deletedOutbox);
        }
    }
}
