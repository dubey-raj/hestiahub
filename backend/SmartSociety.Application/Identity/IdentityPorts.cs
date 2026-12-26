namespace SmartSociety.Application.Identity;

public sealed record IdentityAccount(
    string Id,
    string Username,
    string? Email,
    bool EmailConfirmed,
    bool LockoutEnabled,
    bool IsLockedOut,
    IReadOnlyList<string> Roles);

public sealed record IdentityUserCreation(
    string Username,
    string Email,
    string Password,
    IReadOnlyList<string> Roles);

public interface IIdentityStore
{
    Task<IdentityAccount?> FindByIdAsync(string userId, CancellationToken cancellationToken);

    Task<IdentityAccount?> FindByNormalizedEmailAsync(
        string normalizedEmail, CancellationToken cancellationToken);

    Task<IdentityAccount?> FindByNormalizedUsernameAsync(
        string normalizedUsername, CancellationToken cancellationToken);

    Task<IReadOnlyList<string>> GetRolesAsync(string userId, CancellationToken cancellationToken);

    Task<bool> IsLockedOutAsync(string userId, CancellationToken cancellationToken);

    Task<bool> VerifyPasswordAsync(
        string userId, string passwordHash, string password, CancellationToken cancellationToken);

    Task<IdentityAccount> CreateAsync(
        IdentityUserCreation request, CancellationToken cancellationToken);

    Task AssignRolesAsync(
        string userId, IReadOnlyList<string> roles, CancellationToken cancellationToken);
}

public sealed record AccountCredentialStateRecord(
    string UserId,
    bool MustChangePassword,
    DateTimeOffset InitialPasswordIssuedAt,
    DateTimeOffset? PasswordChangedAt,
    string? LastResetBy,
    DateTimeOffset? LastResetAt);

public interface IAccountCredentialStore
{
    Task<AccountCredentialStateRecord?> FindAsync(
        string userId, CancellationToken cancellationToken);
    Task CreateAsync(
        AccountCredentialStateRecord state, CancellationToken cancellationToken);
    Task<bool> ChangePasswordAsync(
        string username, string currentPassword, string newPassword,
        DateTimeOffset changedAt, CancellationToken cancellationToken);
    Task<string> ResetPasswordAsync(
        string userId, string actorId, string temporaryPassword,
        DateTimeOffset resetAt, CancellationToken cancellationToken);
}

public sealed record RefreshSessionRecord(
    Guid Id,
    string UserId,
    string TokenHash,
    DateTimeOffset ExpiresAt,
    DateTimeOffset? RevokedAt);

public sealed record RefreshSessionCreation(
    string UserId,
    string TokenHash,
    DateTimeOffset ExpiresAt);

public sealed record RefreshSessionRotation(
    Guid SessionId,
    string CurrentTokenHash,
    string ReplacementTokenHash,
    DateTimeOffset ReplacementExpiresAt);

public interface ISessionStore
{
    Task<RefreshSessionRecord> CreateAsync(
        RefreshSessionCreation request, CancellationToken cancellationToken);

    Task<RefreshSessionRecord?> RotateAsync(
        RefreshSessionRotation request, CancellationToken cancellationToken);

    Task<bool> RevokeAsync(
        string userId, string tokenHash, DateTimeOffset revokedAt,
        CancellationToken cancellationToken);

    Task<bool> IsActiveAsync(
        Guid sessionId, string userId, DateTimeOffset asOf, CancellationToken cancellationToken);

    Task RevokeAllAsync(
        string userId, DateTimeOffset revokedAt, CancellationToken cancellationToken);
}
