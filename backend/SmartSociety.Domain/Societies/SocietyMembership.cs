namespace SmartSociety.Domain.Societies;

public enum SocietyMembershipStatus
{
    Active = 1,
    Suspended = 2,
    Ended = 3
}

public sealed class SocietyMembership
{
    public Guid Id { get; set; }
    public Guid SocietyId { get; set; }
    public required string UserId { get; set; }
    public required SocietyMembershipStatus Status { get; set; }
}

public sealed class SocietyRoleAssignment
{
    public Guid Id { get; set; }
    public Guid MembershipId { get; set; }
    public required string Role { get; set; }
    public CivilDate EffectiveFrom { get; set; }
    public CivilDate? EffectiveUntil { get; set; }
}

public sealed class RolePermission
{
    public Guid Id { get; set; }
    public Guid SocietyId { get; set; }
    public required string Role { get; set; }
    public required string Resource { get; set; }
    public required string Action { get; set; }
}
