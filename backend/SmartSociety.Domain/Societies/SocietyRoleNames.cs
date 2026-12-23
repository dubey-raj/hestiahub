namespace SmartSociety.Domain.Societies;

public static class SocietyRoleNames
{
    public const string PlatformAdministrator = "PlatformAdministrator";
    public const string SocietyAdministrator = "SocietyAdministrator";
    public const string Treasurer = "Treasurer";
    public const string CommitteeMember = "CommitteeMember";
    public const string FlatOwner = "FlatOwner";
    public const string Tenant = "Tenant";
    public const string MaintenanceStaff = "MaintenanceStaff";

    public static IReadOnlyCollection<string> Assignable { get; } = new HashSet<string>(
    [
        SocietyAdministrator, Treasurer, CommitteeMember, FlatOwner, Tenant, MaintenanceStaff
    ]);
}
