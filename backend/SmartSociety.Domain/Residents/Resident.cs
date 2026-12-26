namespace SmartSociety.Domain.Residents;

public enum ResidentStatus
{
    Active = 1,
    Inactive = 2
}

public sealed class Resident
{
    public Guid Id { get; set; }
    public Guid SocietyId { get; set; }
    public string? UserId { get; set; }
    public required string FullName { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? EmergencyContact { get; set; }
    public ResidentStatus Status { get; set; } = ResidentStatus.Active;
}

public sealed class FamilyMember
{
    public Guid Id { get; set; }
    public Guid SocietyId { get; set; }
    public Guid ResidentId { get; set; }
    public Guid? HouseholdAssignmentId { get; set; }
    public Guid? PersonProfileId { get; set; }
    public required string Name { get; set; }
    public required string Relationship { get; set; }
    public CivilDate EffectiveFrom { get; set; }
    public CivilDate? EffectiveUntil { get; set; }
}

public sealed class Ownership
{
    public Guid Id { get; set; }
    public Guid SocietyId { get; set; }
    public Guid FlatId { get; set; }
    public Guid ResidentId { get; set; }
    public CivilDate EffectiveFrom { get; set; }
    public CivilDate? EffectiveUntil { get; set; }
}

public sealed class Occupancy
{
    public Guid Id { get; set; }
    public Guid SocietyId { get; set; }
    public Guid FlatId { get; set; }
    public Guid ResidentId { get; set; }
    public required string OccupantType { get; set; }
    public CivilDate MoveInDate { get; set; }
    public CivilDate? MoveOutDate { get; set; }
}
