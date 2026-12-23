namespace SmartSociety.Application.Reports;

public sealed record ReportColumn(string Key, string Label);

public sealed record ReportPage(
    IReadOnlyList<Dictionary<string, string>> Items,
    IReadOnlyList<ReportColumn> Columns,
    int Page,
    int PageSize,
    int Total,
    ReportFinancialYears? FinancialYears = null,
    IReadOnlyList<ReportWorksheet>? Worksheets = null);

public sealed record ReportFinancialYears(
    int StartMonth, int CurrentYear, int SelectedYear, IReadOnlyList<int> AvailableYears);

public sealed record ReportWorksheet(
    string Name, IReadOnlyList<Dictionary<string, string>> Items);

public sealed record ReportFilter(
    string ReportType,
    CivilDate? From,
    CivilDate? To,
    int Page,
    int PageSize,
    string Sort,
    string Direction,
    int? FinancialYear = null);

public sealed record ReportExport(string ContentType, string FileName, byte[] Content);

public sealed class ReportValidationException(string message) : InvalidOperationException(message);
public sealed class ReportAuthorizationException(string message) : InvalidOperationException(message);

public interface IReportService
{
    Task<ReportPage> GetAsync(
        string userId, IReadOnlyList<string> roles, Guid societyId, ReportFilter filter,
        CancellationToken cancellationToken);
    Task<ReportExport> ExportAsync(
        string userId, IReadOnlyList<string> roles, Guid societyId, ReportFilter filter,
        string format, CancellationToken cancellationToken);
}
