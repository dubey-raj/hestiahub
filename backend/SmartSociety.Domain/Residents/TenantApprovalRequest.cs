namespace SmartSociety.Domain.Residents;

public enum TenantApprovalStatus
{
    Pending = 1,
    Approved = 2,
    Rejected = 3,
    Withdrawn = 4
}

public sealed class TenantApprovalRequest
{
    public Guid Id { get; set; }
    public Guid SocietyId { get; set; }
    public Guid FlatId { get; set; }
    public Guid PersonProfileId { get; set; }
    public required string Username { get; set; }
    public CivilDate ProposedEffectiveFrom { get; set; }
    public CivilDate? ProposedEffectiveUntil { get; set; }
    public TenantApprovalStatus Status { get; set; }
    public required string SubmittedBy { get; set; }
    public DateTimeOffset SubmittedAt { get; set; }
    public string? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public string? DecisionReason { get; set; }
    public Guid? BatchId { get; set; }
    public Guid? AssignmentId { get; set; }
}
