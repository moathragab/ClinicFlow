namespace ClinicFlow.Server.Common.Domain;

public abstract class AuditableEntity
{
    public Guid Id { get; protected set; }
    public DateTimeOffset CreatedAtUtc { get; protected set; }
    public DateTimeOffset? UpdatedAtUtc { get; protected set; }
}
