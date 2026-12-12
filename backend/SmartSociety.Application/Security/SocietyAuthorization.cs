namespace SmartSociety.Application.Security;

public sealed record SocietyAuthorizationRequest(
    string UserId,
    Guid SocietyId,
    string Resource,
    string Action,
    Guid ResourceId)
{
    public void Validate()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(UserId);
        ArgumentException.ThrowIfNullOrWhiteSpace(Resource);
        ArgumentException.ThrowIfNullOrWhiteSpace(Action);
        if (SocietyId == Guid.Empty || ResourceId == Guid.Empty)
        {
            throw new ArgumentException("Society and resource identifiers are required.");
        }
    }
}

public interface ISocietyPermissionReader
{
    // Candidate roles alone do not authorize a specific record.
    Task<IReadOnlyList<string>> GetGrantedRolesAsync(
        SocietyAuthorizationRequest request, CancellationToken cancellationToken);
}

public interface ISocietyResourcePolicy
{
    bool Supports(string resource);
    // Load the resource within the requested society and enforce role-specific visibility.
    Task<bool> IsAllowedAsync(
        SocietyAuthorizationRequest request, string role, CancellationToken cancellationToken);
}

public sealed class SocietyAuthorization(
    ISocietyPermissionReader permissions,
    IEnumerable<ISocietyResourcePolicy> resourcePolicies)
{
    public async Task<bool> IsAllowedAsync(
        SocietyAuthorizationRequest request, CancellationToken cancellationToken)
    {
        // The caller must take UserId from the authenticated principal, not the request body.
        ArgumentNullException.ThrowIfNull(request);
        request.Validate();

        var roles = await permissions.GetGrantedRolesAsync(request, cancellationToken);
        foreach (var role in roles)
        {
            foreach (var policy in resourcePolicies)
            {
                if (policy.Supports(request.Resource) &&
                    await policy.IsAllowedAsync(request, role, cancellationToken))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
