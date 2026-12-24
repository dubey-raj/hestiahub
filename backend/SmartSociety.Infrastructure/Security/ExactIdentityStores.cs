using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SmartSociety.Infrastructure.Persistence;

namespace SmartSociety.Infrastructure.Security;

public sealed class ExactIdentityUserStore(
    SocietyDbContext db,
    IdentityErrorDescriber describer)
    : UserStore<IdentityUser, IdentityRole, SocietyDbContext, string>(db, describer)
{
    public override Task<IdentityUser?> FindByIdAsync(
        string userId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(userId);
        return Guid.TryParse(userId, out _)
            ? base.FindByIdAsync(userId, cancellationToken)
            : Task.FromResult<IdentityUser?>(null);
    }

    public override Task<IdentityUser?> FindByNameAsync(
        string normalizedUserName, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ThrowIfDisposed();
        return Users.SingleOrDefaultAsync(user =>
            user.NormalizedUserName == normalizedUserName &&
            EF.Functions.DataLength(user.NormalizedUserName) ==
                EF.Functions.DataLength(normalizedUserName), cancellationToken);
    }

    public override Task<IdentityUser?> FindByEmailAsync(
        string normalizedEmail, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ThrowIfDisposed();
        return Users.SingleOrDefaultAsync(user =>
            user.NormalizedEmail == normalizedEmail &&
            EF.Functions.DataLength(user.NormalizedEmail) ==
                EF.Functions.DataLength(normalizedEmail), cancellationToken);
    }
}

public sealed class ExactIdentityRoleStore(
    SocietyDbContext db,
    IdentityErrorDescriber describer)
    : RoleStore<IdentityRole, SocietyDbContext, string>(db, describer)
{
    public override Task<IdentityRole?> FindByNameAsync(
        string normalizedName, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ThrowIfDisposed();
        return Roles.SingleOrDefaultAsync(role =>
            role.NormalizedName == normalizedName &&
            EF.Functions.DataLength(role.NormalizedName) ==
                EF.Functions.DataLength(normalizedName), cancellationToken);
    }
}
