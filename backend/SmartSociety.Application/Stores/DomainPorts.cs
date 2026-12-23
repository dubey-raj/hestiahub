using SmartSociety.Domain.Documents;
using SmartSociety.Domain.Residents;
using SmartSociety.Domain.Societies;

namespace SmartSociety.Application.Stores;

public interface ISocietyStore
{
    Task<Society?> FindAsync(Guid societyId, CancellationToken cancellationToken);

    Task<IReadOnlyList<SocietyMembership>> ListMembershipsAsync(
        Guid societyId, CancellationToken cancellationToken);

    Task<IReadOnlyList<SocietyRoleAssignment>> ListRoleAssignmentsAsync(
        Guid societyId, string userId, CancellationToken cancellationToken);

    Task<IReadOnlyList<RolePermission>> ListPermissionsAsync(
        Guid societyId, CancellationToken cancellationToken);

    Task<IReadOnlyList<string>> ResolveEffectiveRolesAsync(
        Guid societyId, string userId, CivilDate asOfDate, CancellationToken cancellationToken);

    Task AddSocietyAsync(Society society, CancellationToken cancellationToken);

    Task AddMembershipAsync(SocietyMembership membership, CancellationToken cancellationToken);

    Task AddRoleAssignmentAsync(
        SocietyRoleAssignment assignment, CancellationToken cancellationToken);
}

public interface IResidentStore
{
    Task<Resident?> FindAsync(
        Guid societyId, Guid residentId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Ownership>> ListOwnershipsAsync(
        Guid societyId, Guid flatId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Occupancy>> ListOccupanciesAsync(
        Guid societyId, Guid flatId, CancellationToken cancellationToken);

    Task<bool> ContainsResidentAsync(
        Guid societyId, Guid residentId, CancellationToken cancellationToken);

    Task AddResidentAsync(Resident resident, CancellationToken cancellationToken);

    Task AddOwnershipAsync(Ownership ownership, CancellationToken cancellationToken);

    Task AddOccupancyAsync(Occupancy occupancy, CancellationToken cancellationToken);
}

public sealed record DocumentContent(
    string FileName,
    string MediaType,
    long Length,
    Stream Content);

public interface IDocumentStorePort
{
    Task ValidateAsync(
        string fileName, string mediaType, long length, Stream content,
        CancellationToken cancellationToken);

    Task<Document> StageAsync(
        Document metadata, Stream content, CancellationToken cancellationToken);

    Task<DocumentContent?> OpenAsync(
        Guid societyId, Guid documentId, CancellationToken cancellationToken);

    Task RemoveAsync(string storageName, CancellationToken cancellationToken);
}
