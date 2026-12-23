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
        if (string.IsNullOrWhiteSpace(UserId))
        {
            throw new ArgumentException("A user identifier is required.", nameof(UserId));
        }
        if (string.IsNullOrWhiteSpace(Resource))
        {
            throw new ArgumentException("A resource is required.", nameof(Resource));
        }
        if (string.IsNullOrWhiteSpace(Action))
        {
            throw new ArgumentException("An action is required.", nameof(Action));
        }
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

public sealed class SocietyAuthorization
{
    private readonly ISocietyPermissionReader _permissions;
    private readonly IEnumerable<ISocietyResourcePolicy> _resourcePolicies;

    public SocietyAuthorization(
        ISocietyPermissionReader permissions,
        IEnumerable<ISocietyResourcePolicy> resourcePolicies)
    {
        _permissions = permissions ?? throw new ArgumentNullException(nameof(permissions));
        _resourcePolicies = resourcePolicies ?? throw new ArgumentNullException(nameof(resourcePolicies));
    }

    public async Task<bool> IsAllowedAsync(
        SocietyAuthorizationRequest request, CancellationToken cancellationToken)
    {
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }
        request.Validate();

        var roles = await _permissions.GetGrantedRolesAsync(request, cancellationToken);
        foreach (var role in roles)
        {
            foreach (var policy in _resourcePolicies)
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
