namespace SmartSociety.Application.Societies;

public sealed record NamedRecord(Guid Id, string Name);

public sealed record SocietyRegistration(string Name, string Address, string FinancialYearDefinition);

public sealed record SocietyCreated(Guid Id, string Name);

public sealed record InitialAdministratorCreated(string UserId, string Email, Guid MembershipId);

public sealed record SocietyUserCreation(
    string Email,
    string Password,
    string Role,
    CivilDate EffectiveFrom,
    CivilDate? EffectiveUntil);

public sealed record SocietyUserCreated(
    string UserId,
    Guid MembershipId,
    string Role,
    string Status,
    CivilDate EffectiveFrom,
    CivilDate? EffectiveUntil);

public sealed record WingRecord(Guid Id, Guid BuildingId, string Name);

public sealed record FloorRecord(Guid Id, Guid WingId, string Name);

public sealed record FlatRecord(
    Guid Id, Guid FloorId, string Identifier, string Type, decimal Area, int ParkingCount, bool UsesSharedParking,
    string OccupancyStatus);

public sealed record MembershipRecord(
    Guid MembershipId, string UserId, string Role, string Status, CivilDate EffectiveFrom, CivilDate? EffectiveUntil);

public sealed record PermissionRecord(string Role, string Resource, string Action);

public sealed record SocietyPage<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total);

public sealed class SocietyValidationException(string message) : InvalidOperationException(message);

public interface ISocietyService
{
    Task<SocietyCreated> RegisterAsync(
        string actorId, SocietyRegistration request, CancellationToken cancellationToken);
    Task<SocietyPage<SocietyCreated>> ListRegisteredAsync(
        int page, int pageSize, CancellationToken cancellationToken);
    Task<InitialAdministratorCreated> CreateInitialAdministratorAsync(
        string actorId, string traceId, Guid societyId, string email, string password,
        CancellationToken cancellationToken);
    Task<SocietyUserCreated> CreateUserAsync(
        string actorId,
        string traceId,
        Guid societyId,
        SocietyUserCreation request,
        CancellationToken cancellationToken);
    Task<SocietyPage<NamedRecord>> ListBuildingsAsync(
        Guid societyId, int page, int pageSize, CancellationToken cancellationToken);
    Task<NamedRecord> CreateBuildingAsync(
        string actorId, string traceId, Guid societyId, string name, CancellationToken cancellationToken);
    Task<SocietyPage<WingRecord>> ListWingsAsync(
        Guid societyId, int page, int pageSize, CancellationToken cancellationToken);
    Task<WingRecord> CreateWingAsync(
        string actorId, string traceId, Guid societyId, Guid buildingId, string name, CancellationToken cancellationToken);
    Task<SocietyPage<FloorRecord>> ListFloorsAsync(
        Guid societyId, int page, int pageSize, CancellationToken cancellationToken);
    Task<FloorRecord> CreateFloorAsync(
        string actorId, string traceId, Guid societyId, Guid wingId, string name, CancellationToken cancellationToken);
    Task<SocietyPage<FlatRecord>> ListFlatsAsync(
        Guid societyId, int page, int pageSize, CancellationToken cancellationToken);
    Task<FlatRecord> CreateFlatAsync(
        string actorId, string traceId, Guid societyId, Guid floorId, string identifier, string type,
        decimal area, int parkingCount, bool usesSharedParking, string occupancyStatus,
        CancellationToken cancellationToken);
    Task<FlatRecord?> GetFlatAsync(Guid societyId, Guid flatId, CancellationToken cancellationToken);
    Task<FlatRecord?> UpdateFlatAsync(
        string actorId, string traceId, Guid societyId, Guid flatId, Guid floorId,
        string identifier, string type, decimal area, int parkingCount, bool usesSharedParking,
        string occupancyStatus,
        CancellationToken cancellationToken);
    Task<SocietyPage<MembershipRecord>> ListMembershipsAsync(
        Guid societyId, int page, int pageSize, CancellationToken cancellationToken);
    Task<MembershipRecord> AssignMembershipAsync(
        string actorId, string traceId, Guid societyId, string userId, string role,
        CivilDate effectiveFrom, CivilDate? effectiveUntil, CancellationToken cancellationToken);
    Task<SocietyPage<PermissionRecord>> ListPermissionsAsync(
        Guid societyId, int page, int pageSize, CancellationToken cancellationToken);
    Task ReplacePermissionsAsync(
        string actorId, string traceId, Guid societyId,
        IReadOnlyList<PermissionRecord> permissions, CancellationToken cancellationToken);
}
