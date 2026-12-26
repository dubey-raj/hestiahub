namespace SmartSociety.Domain.Residents;

public enum AssignmentKind
{
    Owner = 1,
    Tenant = 2
}

public sealed class HouseholdAssignment
{
    public Guid Id { get; set; }
    public Guid SocietyId { get; set; }
    public Guid FlatId { get; set; }
    public Guid PersonProfileId { get; set; }
    public required string AccountId { get; set; }
    public AssignmentKind Kind { get; set; }
    public CivilDate EffectiveFrom { get; set; }
    public CivilDate? EffectiveUntil { get; set; }
    public bool IsPrimary { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public required string CreatedBy { get; set; }
    public string? EndedBy { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public string? EndReason { get; set; }
}

public sealed class LegacyAssignmentReconciliation
{
    public Guid Id { get; set; }
    public Guid SocietyId { get; set; }
    public Guid FlatId { get; set; }
    public required string ConflictType { get; set; }
    public required string LegacyRecordIds { get; set; }
    public DateTimeOffset DetectedAt { get; set; }
    public string? ResolvedBy { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    public string? Resolution { get; set; }
}
