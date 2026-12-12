using Microsoft.EntityFrameworkCore;
using SmartSociety.Application.Security;
using SmartSociety.Domain.Residents;
using SmartSociety.Domain.Societies;
using SmartSociety.Infrastructure.Persistence;

namespace SmartSociety.Infrastructure.Security;

public sealed class ResidentResourcePolicy(SocietyDbContext db) : ISocietyResourcePolicy
{
    public const string Resident = "Resident";
    public const string Family = "FamilyMember";
    public const string Ownership = "Ownership";
    public const string Occupancy = "Occupancy";
    public const string Directory = "DirectoryVisibility";
    public const string Document = "Document";

    private static readonly HashSet<string> Resources =
    [
        Resident, Family, Ownership, Occupancy, Directory, Document
    ];

    public bool Supports(string resource) => Resources.Contains(resource);

    public async Task<bool> IsAllowedAsync(
        SocietyAuthorizationRequest request, string role, CancellationToken cancellationToken)
    {
        if (role == SocietyRoleNames.SocietyAdministrator)
            return true;

        if (request.Action == "Read" && role == SocietyRoleNames.Treasurer &&
            request.Resource is Resident or Ownership or Occupancy)
            return true;

        if (request.Action == "Read" && role is SocietyRoleNames.FlatOwner or SocietyRoleNames.Tenant)
        {
            var residentId = await db.Residents.AsNoTracking()
                .Where(item => item.SocietyId == request.SocietyId && item.UserId == request.UserId &&
                    item.Status == ResidentStatus.Active)
                .Select(item => item.Id).SingleOrDefaultAsync(cancellationToken);
            if (residentId == Guid.Empty)
                return false;
            if (request.Resource == Resident)
                return request.ResourceId == request.SocietyId || request.ResourceId == residentId;
            if (request.Resource == Document)
                return request.ResourceId == request.SocietyId ||
                    await db.Documents.AsNoTracking().AnyAsync(item =>
                        item.Id == request.ResourceId && item.SocietyId == request.SocietyId &&
                        item.OwnerType == Resident && item.OwnerId == residentId, cancellationToken);
            return await OwnsOrOccupiesFlat(
                request.SocietyId, residentId, request.ResourceId, cancellationToken);
        }

        return false;
    }

    private async Task<bool> OwnsOrOccupiesFlat(
        Guid societyId, Guid residentId, Guid flatId, CancellationToken cancellationToken) =>
        await db.Ownerships.AsNoTracking().AnyAsync(item =>
            item.SocietyId == societyId && item.ResidentId == residentId && item.FlatId == flatId,
            cancellationToken) ||
        await db.Occupancies.AsNoTracking().AnyAsync(item =>
            item.SocietyId == societyId && item.ResidentId == residentId && item.FlatId == flatId,
            cancellationToken);
}
