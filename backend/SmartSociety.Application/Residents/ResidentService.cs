using SmartSociety.Domain.Residents;

namespace SmartSociety.Application.Residents;

public sealed record ResidentSummary(
    Guid Id, string FullName, string? Email, string? Phone, string? EmergencyContact, string? UserId,
    ResidentStatus Status);

public sealed record FamilyContact(Guid Id, string Name, string Relationship);

public sealed record OwnershipRecord(
    Guid Id, Guid FlatId, Guid ResidentId, CivilDate EffectiveFrom, CivilDate? EffectiveUntil);

public sealed record OccupancyRecord(
    Guid Id, Guid FlatId, Guid ResidentId, string OccupantType, CivilDate MoveInDate, CivilDate? MoveOutDate);

public sealed record FlatRelationshipRecord(
    Guid Id, Guid FlatId, string BuildingName, string WingName, string Flat,
    string? Owner, CivilDate? OccupiedDate, CivilDate? OccupationEndDate);

public sealed record FlatRelationshipOption(Guid Id, string Label);

public sealed record FlatRelationshipView(
    IReadOnlyList<FlatRelationshipRecord> Items,
    IReadOnlyList<FlatRelationshipOption> Flats,
    IReadOnlyList<FlatRelationshipOption> Residents);

public sealed record DirectoryRule(string Subject, string PermittedField, string AudienceRole);

public sealed record ResidentPage<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total);

public sealed class ResidentValidationException(string message) : InvalidOperationException(message);

public interface IResidentService
{
    Task<ResidentPage<ResidentSummary>> ListAsync(
        string actorId, Guid societyId, IReadOnlyList<string> roles, int page, int pageSize,
        CancellationToken cancellationToken);
    Task<ResidentSummary?> GetAsync(
        string actorId, Guid societyId, Guid residentId, IReadOnlyList<string> roles,
        CancellationToken cancellationToken);
    Task<ResidentSummary> CreateAsync(
        string actorId, string traceId, Guid societyId, string fullName, string? email, string? phone,
        string? emergencyContact, string? userId, ResidentStatus? status,
        CancellationToken cancellationToken);
    Task<ResidentSummary?> UpdateAsync(
        string actorId, string traceId, Guid societyId, Guid residentId, string fullName,
        string? email, string? phone, string? emergencyContact, string? userId, ResidentStatus? status,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<FamilyContact>> ListFamilyAsync(
        Guid societyId, Guid residentId, CancellationToken cancellationToken);
    Task<FamilyContact> AddFamilyAsync(
        string actorId, string traceId, Guid societyId, Guid residentId, string name,
        string relationship, CancellationToken cancellationToken);
    Task<IReadOnlyList<OwnershipRecord>> ListOwnershipsAsync(
        Guid societyId, Guid flatId, CancellationToken cancellationToken);
    Task<OwnershipRecord> AddOwnershipAsync(
        string actorId, string traceId, Guid societyId, Guid flatId, Guid residentId,
        CivilDate effectiveFrom, CivilDate? effectiveUntil, CancellationToken cancellationToken);
    Task<IReadOnlyList<OccupancyRecord>> ListOccupanciesAsync(
        Guid societyId, Guid flatId, CancellationToken cancellationToken);
    Task<OccupancyRecord> AddOccupancyAsync(
        string actorId, string traceId, Guid societyId, Guid flatId, Guid residentId,
        string occupantType, CivilDate moveInDate, CivilDate? moveOutDate,
        CancellationToken cancellationToken);
    Task<FlatRelationshipView> GetFlatRelationshipsAsync(
        Guid societyId, CancellationToken cancellationToken);
    Task<IReadOnlyList<DirectoryRule>> ListDirectoryRulesAsync(
        Guid societyId, CancellationToken cancellationToken);
    Task ReplaceDirectoryRulesAsync(
        string actorId, string traceId, Guid societyId, IReadOnlyList<DirectoryRule> rules,
        CancellationToken cancellationToken);
}
