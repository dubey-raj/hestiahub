namespace SmartSociety.Application.Reports;

public sealed record DashboardCard(string Key, string Label, string Value, string? Kind = null);

public sealed record DashboardProjection(
    string Role,
    IReadOnlyList<DashboardCard> Cards,
    IReadOnlyList<Dictionary<string, string>>? Rows = null,
    DashboardFinancials? Financials = null);

public sealed record DashboardMonth(
    string Month, decimal InvoicesGenerated, decimal PaymentsReceived, decimal PenaltyReceived);

public sealed record DashboardYear(
    int Year, decimal InvoicesGenerated, decimal PaymentsReceived, decimal PenaltyReceived);

public sealed record DashboardFinancials(
    int FinancialYearStartMonth,
    int CurrentFinancialYear,
    IReadOnlyList<int> AvailableFinancialYears,
    IReadOnlyList<DashboardMonth> Monthly,
    IReadOnlyList<DashboardYear> Yearly);

public interface IDashboardService
{
    Task<DashboardProjection> GetAsync(
        string userId, IReadOnlyList<string> roles, Guid societyId,
        CancellationToken cancellationToken);
}
