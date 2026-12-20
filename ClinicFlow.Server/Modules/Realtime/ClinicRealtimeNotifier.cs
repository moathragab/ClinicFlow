using Microsoft.AspNetCore.SignalR;

namespace ClinicFlow.Server.Modules.Realtime;

public interface IClinicRealtimeNotifier
{
    Task NotifyAppointmentChangedAsync(Guid patientId, Guid doctorId, Guid appointmentId, string code, string status, CancellationToken ct = default);
    Task NotifyMedicalRecordChangedAsync(Guid patientId, Guid doctorId, Guid recordId, string action, CancellationToken ct = default);
    Task NotifyNotificationAsync(Guid userId, string eventType, CancellationToken ct = default);
    Task NotifyDirectoryChangedAsync(Guid? doctorId = null, CancellationToken ct = default);
}

public sealed class ClinicRealtimeNotifier(
    IHubContext<ClinicHub> hubContext,
    ILogger<ClinicRealtimeNotifier> logger) : IClinicRealtimeNotifier
{
    public async Task NotifyAppointmentChangedAsync(
        Guid patientId,
        Guid doctorId,
        Guid appointmentId,
        string code,
        string status,
        CancellationToken ct = default)
    {
        var payload = new { appointmentId, doctorId, code, status, occurredAtUtc = DateTimeOffset.UtcNow };
        await SafeSendAsync(
            [RealtimeGroups.User(patientId), RealtimeGroups.Doctor(doctorId), RealtimeGroups.Admin],
            "AppointmentUpdated",
            payload,
            ct);
        await SafeSendAsync(
            [RealtimeGroups.PublicPulse],
            "ClinicPulseChanged",
            new { doctorId, occurredAtUtc = DateTimeOffset.UtcNow },
            ct);
    }

    public async Task NotifyMedicalRecordChangedAsync(
        Guid patientId,
        Guid doctorId,
        Guid recordId,
        string action,
        CancellationToken ct = default)
    {
        var payload = new { recordId, doctorId, action, occurredAtUtc = DateTimeOffset.UtcNow };
        await SafeSendAsync(
            [RealtimeGroups.User(patientId), RealtimeGroups.Doctor(doctorId)],
            "MedicalRecordUpdated",
            payload,
            ct);
    }

    public async Task NotifyNotificationAsync(Guid userId, string eventType, CancellationToken ct = default)
    {
        await SafeSendAsync(
            [RealtimeGroups.User(userId)],
            "NotificationReceived",
            new { eventType, occurredAtUtc = DateTimeOffset.UtcNow },
            ct);
    }

    public async Task NotifyDirectoryChangedAsync(Guid? doctorId = null, CancellationToken ct = default)
    {
        var payload = new { doctorId, occurredAtUtc = DateTimeOffset.UtcNow };
        await SafeSendAsync([RealtimeGroups.PublicPulse, RealtimeGroups.Admin], "DirectoryChanged", payload, ct);
        await SafeSendAsync([RealtimeGroups.PublicPulse], "ClinicPulseChanged", payload, ct);
    }

    private async Task SafeSendAsync(IReadOnlyList<string> groups, string method, object payload, CancellationToken ct)
    {
        try
        {
            await hubContext.Clients.Groups(groups).SendAsync(method, payload, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "SignalR broadcast {Method} failed.", method);
        }
    }
}
