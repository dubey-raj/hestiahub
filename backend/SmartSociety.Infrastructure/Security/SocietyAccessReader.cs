using Microsoft.EntityFrameworkCore;
using SmartSociety.Application.Security;
using SmartSociety.Application.Societies;
using SmartSociety.Domain.Societies;
using SmartSociety.Infrastructure.Persistence;

namespace SmartSociety.Infrastructure.Security;

public sealed class SocietyAccessReader(
    SocietyDbContext db, SocietyWorkflows workflows)
    : ISocietyAccessReader, ISocietyPermissionReader
{
    public async Task<SocietyPage> GetSocietiesAsync(
        string userId, int page, int pageSize, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(page);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pageSize);

        var offset = ((long)page - 1) * pageSize;
        if (offset > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(page), "The requested page is too large.");
        }

        var societies =
            from membership in db.SocietyMemberships.AsNoTracking()
            join society in db.Societies.AsNoTracking() on membership.SocietyId equals society.Id
            where membership.UserId == userId && membership.Status == SocietyMembershipStatus.Active
            select society;

        var total = await societies.CountAsync(cancellationToken);
        var items = await societies.OrderBy(society => society.Name).ThenBy(society => society.Id)
            .Skip((int)offset).Take(pageSize)
            .Select(society => new SocietySummary(society.Id, society.Name)).ToListAsync(cancellationToken);

        return new SocietyPage(items, page, pageSize, total);
    }

    public async Task<IReadOnlyList<string>> GetGrantedRolesAsync(
        SocietyAuthorizationRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        request.Validate();
        var persistedRoles =
            from membership in db.SocietyMemberships.AsNoTracking()
            join assignment in db.SocietyRoleAssignments.AsNoTracking()
                on membership.Id equals assignment.MembershipId
            join permission in db.RolePermissions.AsNoTracking()
                on new { membership.SocietyId, assignment.Role }
                equals new { permission.SocietyId, permission.Role }
            where membership.UserId == request.UserId &&
                membership.SocietyId == request.SocietyId &&
                membership.Status == SocietyMembershipStatus.Active &&
                assignment.Role != SocietyRoleNames.PlatformAdministrator &&
                permission.Resource == request.Resource &&
                EF.Functions.DataLength(permission.Resource) == EF.Functions.DataLength(request.Resource) &&
                permission.Action == request.Action &&
                EF.Functions.DataLength(permission.Action) == EF.Functions.DataLength(request.Action)
            select new SocietyRoleWindow(
                membership.SocietyId,
                assignment.Role,
                assignment.EffectiveFrom,
                assignment.EffectiveUntil);
        var rows = await persistedRoles.ToListAsync(cancellationToken);
        if (IsCanonicalResidentResource(request.Resource))
        {
            var canonicalGrants = workflows.DefaultSocietyPermissions()
                .Where(permission =>
                    permission.Resource == request.Resource &&
                    permission.Action == request.Action)
                .Select(permission => permission.Role)
                .ToHashSet(StringComparer.Ordinal);
            var implicitRows =
                from membership in db.SocietyMemberships.AsNoTracking()
                join assignment in db.SocietyRoleAssignments.AsNoTracking()
                    on membership.Id equals assignment.MembershipId
                where membership.UserId == request.UserId &&
                    membership.SocietyId == request.SocietyId &&
                    membership.Status == SocietyMembershipStatus.Active &&
                    canonicalGrants.Contains(assignment.Role)
                select new SocietyRoleWindow(
                    membership.SocietyId,
                    assignment.Role,
                    assignment.EffectiveFrom,
                    assignment.EffectiveUntil);
            rows.AddRange(await implicitRows.ToListAsync(cancellationToken));
            rows = rows.Distinct().ToList();
        }

        return workflows.ResolveEffectiveRoles(
            rows);
    }

    public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<string>>> GetEffectiveRolesAsync(
        string userId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        var assignments =
            from membership in db.SocietyMemberships.AsNoTracking()
            join assignment in db.SocietyRoleAssignments.AsNoTracking()
                on membership.Id equals assignment.MembershipId
            where membership.UserId == userId &&
                membership.Status == SocietyMembershipStatus.Active &&
                assignment.Role != SocietyRoleNames.PlatformAdministrator
            select new SocietyRoleWindow(
                membership.SocietyId,
                assignment.Role,
                assignment.EffectiveFrom,
                assignment.EffectiveUntil);

        return workflows.ResolveEffectiveRolesBySociety(
            await assignments.ToListAsync(cancellationToken));
    }

    private static bool IsCanonicalResidentResource(string resource) =>
        resource is "HouseholdAssignment" or "HouseholdMember" or
            "TenantApprovalRequest";
}
