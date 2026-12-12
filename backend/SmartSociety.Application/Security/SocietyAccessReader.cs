namespace SmartSociety.Application.Security;

public sealed record SocietySummary(Guid Id, string Name);

public sealed record SocietyPage(IReadOnlyList<SocietySummary> Items, int Page, int PageSize, int Total);

public interface ISocietyAccessReader
{
    Task<SocietyPage> GetSocietiesAsync(string userId, int page, int pageSize, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, IReadOnlyList<string>>> GetEffectiveRolesAsync(
        string userId, CancellationToken cancellationToken);
}
