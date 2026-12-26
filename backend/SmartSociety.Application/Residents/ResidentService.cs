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

public sealed record PrimaryResidentRequest(
    string Username, string FullName, string? Email, string? Phone, string Kind,
    CivilDate EffectiveFrom, CivilDate? EffectiveUntil, string Reason, Guid? ApprovalRequestId = null);

public sealed record PrimaryResidentResult(
    Guid PersonProfileId, string UserId, string Username, Guid AssignmentId,
    string Kind, CivilDate EffectiveFrom, CivilDate? EffectiveUntil, string UnitStatus,
    string? TemporaryPassword, bool PasswordChangeRequired);

public sealed record AssignmentSummary(
    Guid Id, Guid FlatId, Guid PersonProfileId, string? AccountId, string PersonName,
    string Kind, CivilDate EffectiveFrom, CivilDate? EffectiveUntil,
    bool IsCurrent, string? EndReason);

public sealed record HouseholdMemberSummary(
    Guid Id, Guid PersonProfileId, string Name, string Relationship, string? ContactEmail,
    string? ContactPhone, CivilDate EffectiveFrom, CivilDate? EffectiveUntil);

public sealed record HouseholdMemberRequest(
    string Name, string Relationship, string? ContactEmail, string? ContactPhone,
    CivilDate EffectiveFrom);

public sealed record HouseholdView(
    Guid FlatId, string Flat, string UnitStatus, AssignmentSummary? Primary,
    string? PrimaryUsername, bool? PrimaryMustChangePassword,
    IReadOnlyList<HouseholdMemberSummary> Members,
    IReadOnlyList<AssignmentSummary> History);

public sealed record TenantApprovalSubmission(
    Guid FlatId, string Username, string FullName, string? Email, string? Phone,
    CivilDate EffectiveFrom, CivilDate? EffectiveUntil, string Reason);

public sealed record TenantApprovalRequestSummary(
    Guid Id, Guid SocietyId, Guid FlatId, Guid PersonProfileId, string Username,
    string FullName, CivilDate ProposedEffectiveFrom, CivilDate? ProposedEffectiveUntil,
    string Status, Guid? BatchId, Guid? AssignmentId, string Reason,
    DateTimeOffset SubmittedAt, string? DecisionReason, string? TemporaryPassword = null,
    bool? PasswordChangeRequired = null);

public sealed record TenantBulkSubmission(IReadOnlyList<TenantApprovalSubmission> Items);

public sealed record TenantBulkItemResult(
    int Index, TenantApprovalRequestSummary? Item, string? Error);

public sealed record TenantBulkResult(Guid BatchId, IReadOnlyList<TenantBulkItemResult> Items);

public sealed record TenantApprovalDecision(
    string Decision, string? Reason);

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
    Task<PrimaryResidentResult> AssignPrimaryAsync(
        string actorId, string traceId, Guid societyId, Guid flatId,
        PrimaryResidentRequest request, CancellationToken cancellationToken);
    Task<HouseholdView> GetHouseholdAsync(
        Guid societyId, Guid flatId, CancellationToken cancellationToken);
    Task<HouseholdMemberSummary> AddHouseholdMemberAsync(
        string actorId, string traceId, Guid societyId, Guid flatId,
        HouseholdMemberRequest request, CancellationToken cancellationToken);
    Task<HouseholdMemberSummary?> UpdateHouseholdMemberAsync(
        string actorId, string traceId, Guid societyId, Guid flatId, Guid memberId,
        HouseholdMemberRequest request, CancellationToken cancellationToken);
    Task<bool> RemoveHouseholdMemberAsync(
        string actorId, string traceId, Guid societyId, Guid flatId, Guid memberId,
        CancellationToken cancellationToken);
}

public interface ITenantApprovalService
{
    Task<TenantApprovalRequestSummary> SubmitTenantAsync(
        string actorId, string traceId, Guid societyId,
        TenantApprovalSubmission request, CancellationToken cancellationToken);
    Task<TenantBulkResult> SubmitTenantBulkAsync(
        string actorId, string traceId, Guid societyId,
        TenantBulkSubmission request, CancellationToken cancellationToken);
    Task<IReadOnlyList<TenantApprovalRequestSummary>> ListPendingAsync(
        Guid societyId, CancellationToken cancellationToken);
    Task<TenantApprovalRequestSummary?> DecideAsync(
        string actorId, string traceId, Guid societyId, Guid requestId,
        TenantApprovalDecision decision, CancellationToken cancellationToken);
}
