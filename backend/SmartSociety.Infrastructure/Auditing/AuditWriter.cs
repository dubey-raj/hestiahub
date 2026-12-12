using SmartSociety.Application.Auditing;
using SmartSociety.Domain.Auditing;
using SmartSociety.Infrastructure.Persistence;

namespace SmartSociety.Infrastructure.Auditing;

public sealed class AuditWriter(SocietyDbContext db) : IAuditWriter
{
    public void Stage(AuditEvent auditEvent)
    {
        ArgumentNullException.ThrowIfNull(auditEvent);
        ArgumentException.ThrowIfNullOrWhiteSpace(auditEvent.Action);
        ArgumentException.ThrowIfNullOrWhiteSpace(auditEvent.ResourceType);
        if (auditEvent.Id == Guid.Empty || auditEvent.SocietyId == Guid.Empty ||
            auditEvent.ResourceId == Guid.Empty || auditEvent.OccurredAt == default ||
            auditEvent.OccurredAt.Offset != TimeSpan.Zero ||
            !Enum.IsDefined(auditEvent.Outcome) ||
            (auditEvent.ActorId is not null && string.IsNullOrWhiteSpace(auditEvent.ActorId)) ||
            (auditEvent.TraceId is not null && string.IsNullOrWhiteSpace(auditEvent.TraceId)))
        {
            throw new ArgumentException("The audit event contains invalid identifiers or values.", nameof(auditEvent));
        }

        db.AuditEvents.Add(auditEvent);
    }
}
