using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SmartSociety.Application.Identity;
using SmartSociety.Domain.Identity;
using SmartSociety.Infrastructure.Persistence;

namespace SmartSociety.Infrastructure.Identity;

public sealed class AccountCredentialStore(
    SocietyDbContext db,
    UserManager<IdentityUser> users)
    : IAccountCredentialStore
{
    public async Task<AccountCredentialStateRecord?> FindAsync(
        string userId, CancellationToken cancellationToken) =>
        await db.AccountCredentialStates.AsNoTracking()
            .Where(item => item.UserId == userId)
            .Select(item => new AccountCredentialStateRecord(
                item.UserId,
                item.MustChangePassword,
                item.InitialPasswordIssuedAt,
                item.PasswordChangedAt,
                item.LastResetBy,
                item.LastResetAt))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task CreateAsync(
        AccountCredentialStateRecord state, CancellationToken cancellationToken)
    {
        db.AccountCredentialStates.Add(new AccountCredentialState
        {
            UserId = state.UserId,
            MustChangePassword = state.MustChangePassword,
            InitialPasswordIssuedAt = state.InitialPasswordIssuedAt,
            PasswordChangedAt = state.PasswordChangedAt,
            LastResetBy = state.LastResetBy,
            LastResetAt = state.LastResetAt
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> ChangePasswordAsync(
        string username,
        string currentPassword,
        string newPassword,
        DateTimeOffset changedAt,
        CancellationToken cancellationToken)
    {
        var user = await users.FindByNameAsync(username);
        if (user is null)
            return false;

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var result = await users.ChangePasswordAsync(user, currentPassword, newPassword);
        if (!result.Succeeded)
        {
            await transaction.RollbackAsync(cancellationToken);
            return false;
        }
        var state = await db.AccountCredentialStates.SingleAsync(
            item => item.UserId == user.Id, cancellationToken);
        state.MustChangePassword = false;
        state.PasswordChangedAt = changedAt;
        await db.RefreshSessions
            .Where(item => item.UserId == user.Id && item.RevokedAt == null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(item => item.RevokedAt, changedAt),
                cancellationToken);
        await users.UpdateSecurityStampAsync(user);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<string> ResetPasswordAsync(
        string userId,
        string actorId,
        string temporaryPassword,
        DateTimeOffset resetAt,
        CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(userId)
            ?? throw new AccountValidationException("The user account does not exist.");
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var token = await users.GeneratePasswordResetTokenAsync(user);
        var result = await users.ResetPasswordAsync(user, token, temporaryPassword);
        if (!result.Succeeded)
        {
            throw new AccountValidationException(
                string.Join("; ", result.Errors.Select(error => error.Description)));
        }
        var state = await db.AccountCredentialStates.SingleOrDefaultAsync(
            item => item.UserId == user.Id, cancellationToken);
        if (state is null)
        {
            state = new AccountCredentialState
            {
                UserId = user.Id,
                InitialPasswordIssuedAt = resetAt
            };
            db.AccountCredentialStates.Add(state);
        }
        state.MustChangePassword = true;
        state.LastResetBy = actorId;
        state.LastResetAt = resetAt;
        await db.RefreshSessions
            .Where(item => item.UserId == user.Id && item.RevokedAt == null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(item => item.RevokedAt, resetAt),
                cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return temporaryPassword;
    }
}
