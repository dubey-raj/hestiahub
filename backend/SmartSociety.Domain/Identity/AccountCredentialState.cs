namespace SmartSociety.Domain.Identity;

public sealed class AccountCredentialState
{
    public required string UserId { get; set; }
    public bool MustChangePassword { get; set; }
    public DateTimeOffset InitialPasswordIssuedAt { get; set; }
    public DateTimeOffset? PasswordChangedAt { get; set; }
    public string? LastResetBy { get; set; }
    public DateTimeOffset? LastResetAt { get; set; }
}
