using Microsoft.EntityFrameworkCore;
using SmartSociety.Application.Security;
using SmartSociety.Domain.Societies;
using SmartSociety.Infrastructure.Persistence;

namespace SmartSociety.Infrastructure.Security;

public sealed class SocietyProfilePolicy(SocietyDbContext db) : ISocietyResourcePolicy
{
    public const string Resource = "SocietyProfile";
    public const string Read = "Read";
    public const string Update = "Update";

    public bool Supports(string resource) => resource == Resource;

    public Task<bool> IsAllowedAsync(
        SocietyAuthorizationRequest request, string role, CancellationToken cancellationToken)
    {
        if (role != SocietyRoleNames.SocietyAdministrator ||
            request.Action is not (Read or Update) || request.ResourceId != request.SocietyId)
        {
            return Task.FromResult(false);
        }

        return db.Societies.AsNoTracking().AnyAsync(
            society => society.Id == request.SocietyId, cancellationToken);
    }
}
