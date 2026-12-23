using System.Globalization;
using SmartSociety.Application.Infrastructure;
using SmartSociety.Domain.Societies;

namespace SmartSociety.Application.Reports;

public sealed record ReportExportFormat(string Extension, string ContentType);

public sealed class ReportWorkflows
{
    private static readonly IReadOnlyDictionary<
        string, IReadOnlyList<ReportColumn>> Columns =
        new Dictionary<string, IReadOnlyList<ReportColumn>>(
            StringComparer.OrdinalIgnoreCase)
        {
            ["collection"] =
            [
                new("buildingName", "Building"),
                new("wingName", "Wing"),
                new("flatIdentifier", "Flat"),
                new("paymentDate", "Payment date"),
                new("amount", "Amount"),
                new("mode", "Mode"),
                new("status", "Status")
            ],
            ["dues"] =
            [
                new("invoiceId", "Invoice ID"),
                new("buildingName", "Building"),
                new("wingName", "Wing"),
                new("flatIdentifier", "Flat"),
                new("issueDate", "Issue date"),
                new("dueDate", "Due date"),
                new("billed", "Billed"),
                new("collected", "Collected"),
                new("originalOutstanding", "Original outstanding"),
                new("penaltyDue", "Penalty due"),
                new("outstanding", "Total payable"),
                new("status", "Status")
            ],
            ["payment-history"] =
            [
                new("paymentId", "Payment ID"),
                new("buildingName", "Building"),
                new("wingName", "Wing"),
                new("flatIdentifier", "Flat"),
                new("paymentDate", "Payment date"),
                new("amount", "Amount"),
                new("mode", "Mode"),
                new("payerReference", "Payer"),
                new("externalReference", "Reference"),
                new("status", "Status")
            ],
            ["occupancy"] =
            [
                new("buildingName", "Building"),
                new("wingName", "Wing"),
                new("flatIdentifier", "Flat"),
                new("type", "Type"),
                new("area", "Area"),
                new("occupancyStatus", "Occupancy status"),
                new("occupants", "Occupants"),
                new("asOfDate", "As of")
            ],
            ["defaulters"] =
            [
                new("buildingName", "Building"),
                new("wingName", "Wing"),
                new("flatIdentifier", "Flat"),
                new("outstanding", "Total pending amount"),
                new("lastPaidMonthYear", "Last paid"),
                new("daysOverdue", "Days overdue")
            ],
            ["annual-maintenance-collection"] =
            [
                new("flatIdentifier", "Flat")
            ]
        };

    public IReadOnlyList<ReportColumn> GetColumns(string reportType) =>
        Columns[reportType];

    public void EnsureAccess(
        IReadOnlyList<string> roles, string reportType)
    {
        if (!roles.Contains(SocietyRoleNames.SocietyAdministrator) &&
            !roles.Contains(SocietyRoleNames.Treasurer))
        {
            throw new ReportAuthorizationException(
                "This report is not available for the current role.");
        }
    }

    public string ResolveDashboardRole(IReadOnlyList<string> roles)
    {
        if (roles.Contains(SocietyRoleNames.SocietyAdministrator))
        {
            return SocietyRoleNames.SocietyAdministrator;
        }
        if (roles.Contains(SocietyRoleNames.Treasurer))
        {
            return SocietyRoleNames.Treasurer;
        }
        if (roles.Contains(SocietyRoleNames.FlatOwner))
        {
            return SocietyRoleNames.FlatOwner;
        }
        throw new InvalidOperationException(
            "No dashboard is available for the current role.");
    }

    public void Validate(ReportFilter filter)
    {
        if (filter is null)
        {
            throw new ArgumentNullException(nameof(filter));
        }
        if (!Columns.ContainsKey(filter.ReportType))
        {
            throw new ReportValidationException(
                "Report type must be collection, dues, payment-history, occupancy, defaulters, or annual-maintenance-collection.");
        }
        if (filter.From is not null &&
            filter.To is not null &&
            filter.From > filter.To)
        {
            throw new ReportValidationException(
                "The from date cannot be after the to date.");
        }
        if (filter.Page < 1 || filter.PageSize is < 1 or > 100)
        {
            throw new ReportValidationException("Invalid pagination.");
        }
        if (!Columns[filter.ReportType].Any(column =>
                string.Equals(
                    column.Key,
                    filter.Sort,
                    StringComparison.OrdinalIgnoreCase)))
        {
            throw new ReportValidationException(
                $"Sort is invalid for the {filter.ReportType} report.");
        }
        if (filter.Direction is not ("asc" or "desc"))
        {
            throw new ReportValidationException(
                "Direction must be asc or desc.");
        }
    }

    public ReportExportFormat ValidateExport(
        ReportFilter filter, string format)
    {
        if (!string.Equals(
                format, "pdf", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(
                format, "xlsx", StringComparison.OrdinalIgnoreCase))
        {
            throw new ReportValidationException(
                "Format must be pdf or xlsx.");
        }
        if (string.Equals(
                filter.ReportType,
                "annual-maintenance-collection",
                StringComparison.OrdinalIgnoreCase) &&
            string.Equals(format, "pdf", StringComparison.OrdinalIgnoreCase))
        {
            throw new ReportValidationException(
                "Annual maintenance collection summary is available as Excel only.");
        }

        var extension = format.ToLowerInvariant();
        return new ReportExportFormat(
            extension,
            extension == "pdf"
                ? "application/pdf"
                : "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
    }

    public string CanonicalSortKey(ReportFilter filter) =>
        Columns[filter.ReportType].Single(column =>
            string.Equals(
                column.Key,
                filter.Sort,
                StringComparison.OrdinalIgnoreCase)).Key;

    public List<Dictionary<string, string>> SortRows(
        List<Dictionary<string, string>> rows,
        string sort,
        string direction)
    {
        var ordered = direction == "desc"
            ? rows.OrderByDescending(row => SortValue(row[sort]))
            : rows.OrderBy(row => SortValue(row[sort]));
        return ordered
            .ThenBy(row => row.Values.FirstOrDefault() ?? "")
            .ToList();
    }

    public bool InRange(CivilDate value, ReportFilter filter) =>
        (filter.From is null || value >= filter.From) &&
        (filter.To is null || value <= filter.To);

    public int CheckedOffset(int page, int pageSize)
    {
        var offset = ((long)page - 1) * pageSize;
        return offset > int.MaxValue
            ? throw new ReportValidationException(
                "The requested page is too large.")
            : (int)offset;
    }

    public int FinancialYearStartMonth(string definition)
    {
        try
        {
            return CivilDateWorkflows.FinancialYearStartMonth(definition);
        }
        catch (ArgumentException exception)
        {
            throw new ReportValidationException(exception.Message);
        }
    }

    public int FinancialYearStartYear(
        CivilDate date, int startMonth) =>
        CivilDateWorkflows.FinancialYearStartYear(date, startMonth);

    public string Money(decimal amount) =>
        amount.ToString("0.00", CultureInfo.InvariantCulture);

    private static object SortValue(string value) =>
        CivilDate.TryParseExact(
            value,
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var date)
            ? date
            : decimal.TryParse(
                value,
                NumberStyles.Number,
                CultureInfo.InvariantCulture,
                out var number)
                ? number
                : value;
}
