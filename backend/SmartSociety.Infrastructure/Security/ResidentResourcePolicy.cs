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
    public const string Assignment = "HouseholdAssignment";
    public const string HouseholdMember = "HouseholdMember";
    public const string TenantApproval = "TenantApprovalRequest";

    private static readonly HashSet<string> Resources =
    [
        Resident, Family, Ownership, Occupancy, Directory, Document,
        Assignment, HouseholdMember, TenantApproval
    ];

    public bool Supports(string resource) => Resources.Contains(resource);

    public async Task<bool> IsAllowedAsync(
        SocietyAuthorizationRequest request, string role, CancellationToken cancellationToken)
    {
        if (request.Resource == HouseholdMember &&
            request.Action is "Create" or "Update" or "Delete")
        {
            return role == SocietyRoleNames.FlatOwner &&
                await HasActiveAssignment(
                    request.SocietyId,
                    request.UserId,
                    request.ResourceId,
                    cancellationToken);
        }
        if (role == SocietyRoleNames.SocietyAdministrator)
            return true;
        if (role == SocietyRoleNames.CommitteeMember)
            return request.Resource == TenantApproval ||
                request.Resource is Assignment or HouseholdMember;

        if (request.Action == "Read" && role == SocietyRoleNames.Treasurer &&
            request.Resource is Resident or Ownership or Occupancy)
            return true;

        if (request.Resource == TenantApproval && request.Action == "Create" &&
            role == SocietyRoleNames.FlatOwner)
            return request.ResourceId == request.SocietyId;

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
            return await HasActiveAssignment(
                request.SocietyId, request.UserId, request.ResourceId, cancellationToken);
        }

        return false;
    }

    private async Task<bool> HasActiveAssignment(
        Guid societyId, string accountId, Guid flatId, CancellationToken cancellationToken)
    {
        var today = CivilDate.FromDateTime(DateTimeOffset.UtcNow
            .ToOffset(TimeSpan.FromHours(5.5)).DateTime);
        return await db.HouseholdAssignments.AsNoTracking().AnyAsync(item =>
            item.SocietyId == societyId && item.AccountId == accountId &&
            item.FlatId == flatId && item.EffectiveFrom <= today &&
            (item.EffectiveUntil == null || item.EffectiveUntil >= today),
            cancellationToken);
    }
}
