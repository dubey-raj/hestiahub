using System.Text.Json.Serialization;

namespace SmartSociety.Domain.Residents;

[JsonConverter(typeof(JsonStringEnumConverter<ResidentStatus>))]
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
    public required string Name { get; set; }
    public required string Relationship { get; set; }
}

public sealed class Ownership
{
    public Guid Id { get; set; }
    public Guid SocietyId { get; set; }
    public Guid FlatId { get; set; }
    public Guid ResidentId { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveUntil { get; set; }
}

public sealed class Occupancy
{
    public Guid Id { get; set; }
    public Guid SocietyId { get; set; }
    public Guid FlatId { get; set; }
    public Guid ResidentId { get; set; }
    public required string OccupantType { get; set; }
    public DateOnly MoveInDate { get; set; }
    public DateOnly? MoveOutDate { get; set; }
}
