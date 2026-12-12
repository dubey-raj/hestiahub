using Microsoft.EntityFrameworkCore;
using SmartSociety.Application.Security;
using SmartSociety.Domain.Societies;
using SmartSociety.Infrastructure.Persistence;

namespace SmartSociety.Infrastructure.Security;

public sealed class SocietyManagementPolicy(SocietyDbContext db) : ISocietyResourcePolicy
{
    public const string Building = "Building";
    public const string Wing = "Wing";
    public const string Floor = "Floor";
    public const string Flat = "Flat";
    public const string Membership = "SocietyMembership";
    public const string Permission = "RolePermission";

    private static readonly HashSet<string> Resources =
    [
        Building, Wing, Floor, Flat, Membership, Permission
    ];

    public bool Supports(string resource) => Resources.Contains(resource);

    public async Task<bool> IsAllowedAsync(
        SocietyAuthorizationRequest request, string role, CancellationToken cancellationToken)
    {
        var isAdministrator = role == SocietyRoleNames.SocietyAdministrator;
        var isTreasurerFlatRead = role == SocietyRoleNames.Treasurer &&
            request.Resource == Flat && request.Action == "Read";
        if (!isAdministrator && !isTreasurerFlatRead)
            return false;
        if (request.ResourceId == request.SocietyId)
            return await db.Societies.AsNoTracking().AnyAsync(
                society => society.Id == request.SocietyId, cancellationToken);

        return request.Resource switch
        {
            Building => await db.Buildings.AsNoTracking().AnyAsync(item =>
                item.Id == request.ResourceId && item.SocietyId == request.SocietyId, cancellationToken),
            Wing => await db.Wings.AsNoTracking().AnyAsync(item =>
                item.Id == request.ResourceId && item.SocietyId == request.SocietyId, cancellationToken),
            Floor => await db.Floors.AsNoTracking().AnyAsync(item =>
                item.Id == request.ResourceId && item.SocietyId == request.SocietyId, cancellationToken),
            Flat => await db.Flats.AsNoTracking().AnyAsync(item =>
                item.Id == request.ResourceId && item.SocietyId == request.SocietyId, cancellationToken),
            Membership => await db.SocietyMemberships.AsNoTracking().AnyAsync(item =>
                item.Id == request.ResourceId && item.SocietyId == request.SocietyId, cancellationToken),
            _ => false
        };
    }
}
