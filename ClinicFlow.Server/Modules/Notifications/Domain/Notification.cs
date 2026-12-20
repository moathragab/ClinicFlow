using System.Text.Json;
using ClinicFlow.Server.Modules.Identity.Domain;

namespace ClinicFlow.Server.Modules.Notifications.Domain;

public sealed class Notification
{
    private Notification() { }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public User User { get; private set; } = null!;
    public string Title { get; private set; } = string.Empty;
    public string TitleAr { get; private set; } = string.Empty;
    public string Body { get; private set; } = string.Empty;
    public string BodyAr { get; private set; } = string.Empty;
    public string EventType { get; private set; } = string.Empty;
    public bool IsRead { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }

    public static Notification Create(Guid userId, string eventType, string title, string titleAr, string body, string bodyAr) => new()
    {
        Id = Guid.CreateVersion7(),
        UserId = userId,
        EventType = eventType,
        Title = title,
        TitleAr = titleAr,
        Body = body,
        BodyAr = bodyAr,
        IsRead = false,
        CreatedAtUtc = DateTimeOffset.UtcNow
    };

    public void MarkRead() => IsRead = true;
}

public sealed class OutboxMessage
{
    private OutboxMessage() { }

    public Guid Id { get; private set; }
    public string EventType { get; private set; } = string.Empty;
    public string PayloadJson { get; private set; } = string.Empty;
    public DateTimeOffset OccurredAtUtc { get; private set; }
    public DateTimeOffset? ProcessedAtUtc { get; private set; }
    public int RetryCount { get; private set; }
    public string? LastError { get; private set; }

    public static OutboxMessage Create(string eventType, object payload) => new()
    {
        Id = Guid.CreateVersion7(),
        EventType = eventType,
        PayloadJson = JsonSerializer.Serialize(payload),
        OccurredAtUtc = DateTimeOffset.UtcNow
    };

    public void MarkProcessed() => ProcessedAtUtc = DateTimeOffset.UtcNow;

    public void RecordFailure(string error)
    {
        RetryCount++;
        LastError = error.Length > 500 ? error[..500] : error;
    }
}
