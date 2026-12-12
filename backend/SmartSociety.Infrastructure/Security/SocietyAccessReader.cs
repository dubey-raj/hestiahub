using Microsoft.EntityFrameworkCore;
using SmartSociety.Application.Security;
using SmartSociety.Domain.Societies;
using SmartSociety.Infrastructure.Persistence;

namespace SmartSociety.Infrastructure.Security;

public sealed class SocietyAccessReader(SocietyDbContext db, TimeProvider timeProvider)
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
        var today = TodayInIndia();
        var roles =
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
                assignment.EffectiveFrom <= today &&
                (assignment.EffectiveUntil == null || assignment.EffectiveUntil >= today) &&
                permission.Resource == request.Resource && permission.Action == request.Action
            select assignment.Role;

        return await roles.Distinct().ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<string>>> GetEffectiveRolesAsync(
        string userId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        var today = TodayInIndia();
        var assignments =
            from membership in db.SocietyMemberships.AsNoTracking()
            join assignment in db.SocietyRoleAssignments.AsNoTracking()
                on membership.Id equals assignment.MembershipId
            where membership.UserId == userId &&
                membership.Status == SocietyMembershipStatus.Active &&
                assignment.Role != SocietyRoleNames.PlatformAdministrator &&
                assignment.EffectiveFrom <= today &&
                (assignment.EffectiveUntil == null || assignment.EffectiveUntil >= today)
            select new { membership.SocietyId, assignment.Role };

        var effectiveAssignments = await assignments.ToListAsync(cancellationToken);
        return effectiveAssignments
            .GroupBy(item => item.SocietyId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<string>)group.Select(item => item.Role)
                    .Distinct(StringComparer.Ordinal)
                    .Order(StringComparer.Ordinal)
                    .ToArray());
    }

    private DateOnly TodayInIndia() =>
        DateOnly.FromDateTime(timeProvider.GetUtcNow().ToOffset(TimeSpan.FromHours(5.5)).DateTime);
}
