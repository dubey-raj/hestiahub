namespace SmartSociety.Domain.Auditing;

public enum AuditOutcome
{
    Allowed = 1,
    Denied = 2,
    Succeeded = 3,
    Failed = 4
}

public sealed class AuditEvent
{
    public Guid Id { get; set; }
    public Guid? SocietyId { get; set; }
    public string? ActorId { get; set; }
    public required string Action { get; set; }
    public required string ResourceType { get; set; }
    public Guid? ResourceId { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public required AuditOutcome Outcome { get; set; }
    public string? TraceId { get; set; }
}
