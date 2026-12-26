using System.Globalization;
using System.IO.Compression;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SmartSociety.Application.Reports;
using SmartSociety.Application.Billing;
using SmartSociety.Application.Infrastructure;
using SmartSociety.Domain.Billing;
using SmartSociety.Domain.Payments;
using SmartSociety.Domain.Residents;
using SmartSociety.Domain.Societies;
using SmartSociety.Infrastructure.Persistence;

namespace SmartSociety.Infrastructure.Reports;

public sealed class ReportService(
    SocietyDbContext db, IPenaltyCalculator penalties, IClock clock,
    ReportWorkflows workflows) : IReportService
{
    public async Task<ReportPage> GetAsync(
        string userId, IReadOnlyList<string> roles, Guid societyId, ReportFilter filter,
        CancellationToken cancellationToken)
    {
        workflows.Validate(filter);
        workflows.EnsureAccess(roles, filter.ReportType);
        IReadOnlyList<ReportColumn> columns = workflows.GetColumns(
            filter.ReportType);
        ReportFinancialYears? financialYears = null;
        List<Dictionary<string, string>> rows;
        if (string.Equals(
                filter.ReportType, "annual-maintenance-collection", StringComparison.OrdinalIgnoreCase))
        {
            var summary = await AnnualMaintenanceCollectionAsync(
                societyId, filter.FinancialYear, cancellationToken);
            rows = summary.Rows;
            columns = summary.Columns;
            financialYears = summary.FinancialYears;
        }
        else
        {
            rows = filter.ReportType.ToLowerInvariant() switch
            {
                "collection" => await CollectionAsync(societyId, filter, cancellationToken),
                "dues" => await DuesAsync(userId, roles, societyId, filter, cancellationToken),
                "payment-history" => await PaymentHistoryAsync(
                    userId, roles, societyId, filter, cancellationToken),
                "occupancy" => await OccupancyAsync(societyId, filter, cancellationToken),
                "defaulters" => await DefaultersAsync(societyId, cancellationToken),
                _ => throw new ReportValidationException("Unsupported report type.")
            };
        }
        var sorted = workflows.SortRows(
            rows, workflows.CanonicalSortKey(filter), filter.Direction);
        var total = sorted.Count;
        var page = sorted.Skip(
                workflows.CheckedOffset(filter.Page, filter.PageSize))
            .Take(filter.PageSize).ToList();
        return new ReportPage(
            page, columns, filter.Page, filter.PageSize, total, financialYears);
    }

    public async Task<ReportExport> ExportAsync(
        string userId, IReadOnlyList<string> roles, Guid societyId, ReportFilter filter,
        string format, CancellationToken cancellationToken)
    {
        var exportFormat = workflows.ValidateExport(filter, format);
        var isAnnualMaintenanceCollection = string.Equals(
            filter.ReportType, "annual-maintenance-collection", StringComparison.OrdinalIgnoreCase);
        ReportPage report;
        if (string.Equals(filter.ReportType, "defaulters", StringComparison.OrdinalIgnoreCase))
        {
            workflows.Validate(filter);
            workflows.EnsureAccess(roles, filter.ReportType);
            var rows = workflows.SortRows(
                await DefaultersAsync(societyId, cancellationToken),
                workflows.CanonicalSortKey(filter), filter.Direction);
            report = new ReportPage(
                rows,
                workflows.GetColumns(filter.ReportType),
                1,
                Math.Max(1, rows.Count),
                rows.Count);
        }
        else if (isAnnualMaintenanceCollection)
        {
            workflows.Validate(filter);
            workflows.EnsureAccess(roles, filter.ReportType);
            var summary = await AnnualMaintenanceCollectionAsync(
                societyId, filter.FinancialYear, cancellationToken);
            var rows = workflows.SortRows(
                summary.Rows,
                workflows.CanonicalSortKey(filter),
                filter.Direction);
            report = new ReportPage(
                rows, summary.Columns, 1, Math.Max(1, rows.Count), rows.Count,
                summary.FinancialYears, summary.Worksheets);
        }
        else
        {
            report = await GetAsync(userId, roles, societyId, filter, cancellationToken);
        }
        var extension = exportFormat.Extension;
        var content = exportFormat.Extension == "pdf"
            ? ReportPdfSerializer.Serialize(filter.ReportType, report)
            : XlsxReportSerializer.Serialize(report);
        return new ReportExport(
            exportFormat.ContentType,
            $"{filter.ReportType}-{clock.UtcNow:yyyyMMddHHmmss}.{extension}",
            content);
    }

    private async Task<AnnualMaintenanceCollection> AnnualMaintenanceCollectionAsync(
        Guid societyId, int? requestedFinancialYear, CancellationToken cancellationToken)
    {
        var definition = await db.Societies.AsNoTracking()
            .Where(item => item.Id == societyId)
            .Select(item => item.FinancialYearDefinition)
            .SingleAsync(cancellationToken);
        var startMonth = workflows.FinancialYearStartMonth(definition);
        var today = IndiaToday();
        var currentFinancialYear = workflows.FinancialYearStartYear(today, startMonth);
        var firstPaymentDate = await db.Payments.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.Status == PaymentStatus.Recorded)
            .OrderBy(item => item.PaymentDate)
            .Select(item => (CivilDate?)item.PaymentDate)
            .FirstOrDefaultAsync(cancellationToken);
        var firstFinancialYear = firstPaymentDate is null
            ? currentFinancialYear
            : Math.Min(currentFinancialYear, workflows.FinancialYearStartYear(firstPaymentDate.Value, startMonth));
        var availableYears = Enumerable.Range(
            firstFinancialYear, currentFinancialYear - firstFinancialYear + 1).ToList();
        var selectedFinancialYear = requestedFinancialYear ?? currentFinancialYear;
        if (!availableYears.Contains(selectedFinancialYear))
            throw new ReportValidationException("The selected financial year is not available.");

        var yearStart = new CivilDate(selectedFinancialYear, startMonth, 1);
        var yearEndExclusive = yearStart.AddYears(1);
        var payments = await db.Payments.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.Status == PaymentStatus.Recorded &&
                item.PaymentDate >= yearStart && item.PaymentDate < yearEndExclusive)
            .Select(item => new { item.FlatId, item.PaymentDate, item.Amount })
            .ToListAsync(cancellationToken);
        var totalsByFlatAndMonth = payments
            .GroupBy(item => new { item.FlatId, item.PaymentDate.Month })
            .ToDictionary(
                group => (group.Key.FlatId, group.Key.Month),
                group => group.Sum(item => item.Amount));
        var flats = await (
            from flat in db.Flats.AsNoTracking()
            join floor in db.Floors.AsNoTracking() on flat.FloorId equals floor.Id
            join wing in db.Wings.AsNoTracking() on floor.WingId equals wing.Id
            join building in db.Buildings.AsNoTracking() on wing.BuildingId equals building.Id
            where flat.SocietyId == societyId && floor.SocietyId == societyId &&
                wing.SocietyId == societyId && building.SocietyId == societyId
            select new
            {
                flat.Id,
                flat.Identifier,
                BuildingName = building.Name,
                WingName = wing.Name
            }).ToListAsync(cancellationToken);
        var activeOwners = await (
            from assignment in db.HouseholdAssignments.AsNoTracking()
            join resident in db.Residents.AsNoTracking()
                on new { ResidentId = assignment.PersonProfileId, assignment.SocietyId }
                equals new { ResidentId = resident.Id, resident.SocietyId }
            where assignment.SocietyId == societyId && assignment.EffectiveFrom <= today &&
                (assignment.EffectiveUntil == null || assignment.EffectiveUntil >= today) &&
                resident.Status == ResidentStatus.Active
            select new { assignment.FlatId, resident.FullName })
            .ToListAsync(cancellationToken);
        var ownerNamesByFlat = activeOwners.GroupBy(item => item.FlatId)
            .ToDictionary(
                group => group.Key,
                group => string.Join(", ", group.Select(item => item.FullName)
                    .Distinct(StringComparer.Ordinal)
                    .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)));

        var columns = new List<ReportColumn>
        {
            new("buildingName", "Building"),
            new("wingName", "Wing"),
            new("flatIdentifier", "Flat"),
            new("name", "Name")
        };
        for (var offset = 0; offset < 12; offset++)
        {
            var month = yearStart.AddMonths(offset);
            columns.Add(new ReportColumn(
                MonthColumnKey(month.Month),
                month.ToString("MMM", CultureInfo.InvariantCulture).ToUpperInvariant()));
        }
        columns.Add(new ReportColumn("total", "TOTAL"));

        var rows = new List<Dictionary<string, string>>(flats.Count);
        foreach (var flat in flats)
        {
            var fields = new List<(string Key, string Value)>
            {
                ("buildingName", flat.BuildingName),
                ("wingName", flat.WingName),
                ("flatIdentifier", flat.Identifier),
                ("name", ownerNamesByFlat.GetValueOrDefault(flat.Id, ""))
            };
            decimal total = 0;
            for (var offset = 0; offset < 12; offset++)
            {
                var month = yearStart.AddMonths(offset);
                var amount = totalsByFlatAndMonth.GetValueOrDefault((flat.Id, month.Month));
                total += amount;
                fields.Add((MonthColumnKey(month.Month), amount == 0 ? "" : workflows.Money(amount)));
            }
            fields.Add(("total", workflows.Money(total)));
            rows.Add(Row(fields.ToArray()));
        }

        var worksheets = rows
            .GroupBy(row => new
            {
                BuildingName = row["buildingName"],
                WingName = row["wingName"]
            })
            .OrderBy(group => group.Key.BuildingName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(group => group.Key.WingName, StringComparer.OrdinalIgnoreCase)
            .Select(group =>
            {
                var sheetRows = workflows.SortRows(group.ToList(), "flatIdentifier", "asc");
                var monthTotals = columns
                    .Where(column => column.Key.StartsWith("month", StringComparison.Ordinal))
                    .ToDictionary(
                        column => column.Key,
                        column => sheetRows.Sum(row =>
                        {
                            var value = row[column.Key];
                            return string.IsNullOrEmpty(value)
                                ? 0
                                : decimal.Parse(value, NumberStyles.Number, CultureInfo.InvariantCulture);
                        }));
                var totalFields = new List<(string Key, string Value)>
                {
                    ("buildingName", group.Key.BuildingName),
                    ("wingName", group.Key.WingName),
                    ("flatIdentifier", ""),
                    ("name", "TOTAL")
                };
                foreach (var column in columns.Where(column =>
                             column.Key.StartsWith("month", StringComparison.Ordinal)))
                    totalFields.Add((column.Key, workflows.Money(monthTotals[column.Key])));
                totalFields.Add(("total", workflows.Money(monthTotals.Values.Sum())));
                sheetRows.Add(Row(totalFields.ToArray()));
                return new ReportWorksheet(
                    $"{group.Key.BuildingName} - {group.Key.WingName}", sheetRows);
            }).ToList();
        if (worksheets.Count == 0)
            worksheets.Add(new ReportWorksheet("Annual Summary", []));

        return new AnnualMaintenanceCollection(
            rows,
            columns,
            new ReportFinancialYears(startMonth, currentFinancialYear, selectedFinancialYear, availableYears),
            worksheets);
    }

    private async Task<List<Dictionary<string, string>>> DefaultersAsync(
        Guid societyId, CancellationToken cancellationToken)
    {
        var today = IndiaToday();
        var invoices = await db.Invoices.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.Status != InvoiceStatus.Cancelled)
            .Join(db.Flats.AsNoTracking().Where(item => item.SocietyId == societyId),
                invoice => invoice.FlatId, flat => flat.Id, (invoice, flat) => new { invoice, flat })
            .ToListAsync(cancellationToken);
        var invoiceIds = invoices.Select(item => item.invoice.Id).ToList();
        var allocations = await db.PaymentAllocations.AsNoTracking()
            .Where(item => item.SocietyId == societyId && invoiceIds.Contains(item.InvoiceId))
            .GroupBy(item => item.InvoiceId)
            .Select(group => new { InvoiceId = group.Key, Amount = group.Sum(item => item.Amount) })
            .ToDictionaryAsync(item => item.InvoiceId, item => item.Amount, cancellationToken);
        var reversals = await db.FinancialAdjustmentAllocations.AsNoTracking()
            .Where(item => item.SocietyId == societyId && invoiceIds.Contains(item.InvoiceId))
            .GroupBy(item => item.InvoiceId)
            .Select(group => new { InvoiceId = group.Key, Amount = group.Sum(item => item.Amount) })
            .ToDictionaryAsync(item => item.InvoiceId, item => item.Amount, cancellationToken);
        var overdueItems = new List<(Guid FlatId, string FlatIdentifier, CivilDate DueDate, decimal Outstanding)>();
        foreach (var item in invoices)
        {
            if (item.invoice.DueDate >= today)
                continue;
            var originalOutstanding = item.invoice.Total -
                allocations.GetValueOrDefault(item.invoice.Id) -
                reversals.GetValueOrDefault(item.invoice.Id);
            var penalty = await penalties.ProjectAsync(
                societyId, item.invoice.Id, today, cancellationToken);
            var outstanding = originalOutstanding + penalty.Due;
            if (outstanding > 0)
                overdueItems.Add((item.invoice.FlatId, item.flat.Identifier, item.invoice.DueDate, outstanding));
        }
        var defaulters = overdueItems
            .GroupBy(item => new { item.FlatId, item.FlatIdentifier })
            .Select(group => new
            {
                group.Key.FlatId,
                group.Key.FlatIdentifier,
                Outstanding = group.Sum(item => item.Outstanding),
                OldestDue = group.Min(item => item.DueDate)
            })
            .OrderByDescending(item => item.Outstanding)
            .ThenBy(item => item.OldestDue)
            .ThenBy(item => item.FlatIdentifier)
            .ToList();
        var flatIds = defaulters.Select(item => item.FlatId).ToList();
        var locationsByFlat = await FlatLocationsAsync(societyId, flatIds, cancellationToken);
        var latestPayments = await db.Payments.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.Status == PaymentStatus.Recorded &&
                flatIds.Contains(item.FlatId))
            .GroupBy(item => item.FlatId)
            .Select(group => new { FlatId = group.Key, PaymentDate = group.Max(item => item.PaymentDate) })
            .ToDictionaryAsync(item => item.FlatId, item => item.PaymentDate, cancellationToken);

        return defaulters.Select(item =>
        {
            var location = locationsByFlat[item.FlatId];
            var lastPaid = latestPayments.GetValueOrDefault(item.FlatId);
            return Row(
                ("buildingName", location.BuildingName),
                ("wingName", location.WingName),
                ("flatIdentifier", item.FlatIdentifier),
                ("outstanding", workflows.Money(item.Outstanding)),
                ("lastPaidMonthYear", lastPaid == default
                    ? "Never"
                    : lastPaid.ToString("MMMM yyyy", CultureInfo.InvariantCulture)),
                ("daysOverdue", (today.DayNumber - item.OldestDue.DayNumber)
                    .ToString(CultureInfo.InvariantCulture)));
        }).ToList();
    }

    private async Task<List<Dictionary<string, string>>> CollectionAsync(
        Guid societyId, ReportFilter filter, CancellationToken cancellationToken)
    {
        var rows = await db.Payments.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.Status == PaymentStatus.Recorded)
            .Join(db.Flats.AsNoTracking().Where(item => item.SocietyId == societyId),
                payment => payment.FlatId, flat => flat.Id, (payment, flat) => new { payment, flat })
            .ToListAsync(cancellationToken);
        var filteredRows = rows.Where(item => workflows.InRange(item.payment.PaymentDate, filter)).ToList();
        var locations = await FlatLocationsAsync(
            societyId, filteredRows.Select(item => item.flat.Id).Distinct().ToList(), cancellationToken);
        return filteredRows.Select(item =>
        {
            var location = locations[item.flat.Id];
            return Row(
                ("buildingName", location.BuildingName),
                ("wingName", location.WingName),
                ("flatIdentifier", item.flat.Identifier),
                ("paymentDate", item.payment.PaymentDate.ToString("yyyy-MM-dd")),
                ("amount", workflows.Money(item.payment.Amount)),
                ("mode", item.payment.Mode),
                ("status", item.payment.Status.ToString()));
        }).ToList();
    }

    private async Task<List<Dictionary<string, string>>> DuesAsync(
        string userId, IReadOnlyList<string> roles, Guid societyId, ReportFilter filter,
        CancellationToken cancellationToken)
    {
        var invoices = await (
            from invoice in db.Invoices.AsNoTracking()
                .Where(item => item.SocietyId == societyId && item.Status != InvoiceStatus.Cancelled)
            join flat in db.Flats.AsNoTracking().Where(item => item.SocietyId == societyId)
                on invoice.FlatId equals flat.Id
            join cycle in db.BillingCycles.AsNoTracking().Where(item => item.SocietyId == societyId)
                on new { invoice.CycleId, invoice.SocietyId }
                equals new { CycleId = cycle.Id, cycle.SocietyId }
            select new { invoice, flat, cycle })
            .ToListAsync(cancellationToken);
        var allowedFlats = await OwnerFlatScopeAsync(
            userId, roles, societyId,
            invoices.Select(item => (item.invoice.FlatId, item.invoice.IssueDate)), cancellationToken);
        if (allowedFlats is not null)
            invoices = invoices.Where(item => allowedFlats.Contains((item.invoice.FlatId, item.invoice.IssueDate))).ToList();
        var invoiceIds = invoices.Select(item => item.invoice.Id).ToList();
        var paid = await db.PaymentAllocations.AsNoTracking()
            .Where(item => item.SocietyId == societyId && invoiceIds.Contains(item.InvoiceId))
            .GroupBy(item => item.InvoiceId)
            .Select(group => new { InvoiceId = group.Key, Amount = group.Sum(item => item.Amount) })
            .ToDictionaryAsync(item => item.InvoiceId, item => item.Amount, cancellationToken);
        var reversed = await db.FinancialAdjustmentAllocations.AsNoTracking()
            .Where(item => item.SocietyId == societyId && invoiceIds.Contains(item.InvoiceId))
            .GroupBy(item => item.InvoiceId)
            .Select(group => new { InvoiceId = group.Key, Amount = group.Sum(item => item.Amount) })
            .ToDictionaryAsync(item => item.InvoiceId, item => item.Amount, cancellationToken);
        var locations = await FlatLocationsAsync(
            societyId, invoices.Select(item => item.flat.Id).Distinct().ToList(), cancellationToken);
        var dueRows = new List<Dictionary<string, string>>();
        foreach (var item in invoices.Where(item => workflows.InRange(item.invoice.IssueDate, filter)))
        {
            var collected = paid.GetValueOrDefault(item.invoice.Id) +
                reversed.GetValueOrDefault(item.invoice.Id);
            var originalOutstanding = decimal.Max(0, item.invoice.Total - collected);
            var penalty = await penalties.ProjectAsync(
                societyId, item.invoice.Id, IndiaToday(), cancellationToken);
            var outstanding = originalOutstanding + penalty.Due;
            if (outstanding <= 0)
                continue;
            var location = locations[item.flat.Id];
            var billingPeriod = item.cycle.StartDate.ToString("MMMM-yyyy", CultureInfo.InvariantCulture);
            dueRows.Add(Row(
                ("invoiceId", $"{billingPeriod} : {item.invoice.Id:D}"),
                ("buildingName", location.BuildingName),
                ("wingName", location.WingName),
                ("flatIdentifier", item.flat.Identifier),
                ("issueDate", item.invoice.IssueDate.ToString("yyyy-MM-dd")),
                ("dueDate", item.invoice.DueDate.ToString("yyyy-MM-dd")),
                ("billed", workflows.Money(item.invoice.Total)),
                ("collected", workflows.Money(collected)),
                ("originalOutstanding", workflows.Money(originalOutstanding)),
                ("penaltyDue", workflows.Money(penalty.Due)),
                ("outstanding", workflows.Money(outstanding)),
                ("status", item.invoice.Status.ToString())));
        }
        return dueRows;
    }

    private CivilDate IndiaToday() => clock.IndiaToday();

    private static string MonthColumnKey(int month) => $"month{month:D2}";

    private async Task<List<Dictionary<string, string>>> PaymentHistoryAsync(
        string userId, IReadOnlyList<string> roles, Guid societyId, ReportFilter filter,
        CancellationToken cancellationToken)
    {
        var payments = await db.Payments.AsNoTracking()
            .Where(item => item.SocietyId == societyId)
            .Join(db.Flats.AsNoTracking().Where(item => item.SocietyId == societyId),
                payment => payment.FlatId, flat => flat.Id, (payment, flat) => new { payment, flat })
            .ToListAsync(cancellationToken);
        var allowedFlats = await OwnerFlatScopeAsync(
            userId, roles, societyId,
            payments.Select(item => (item.payment.FlatId, item.payment.PaymentDate)), cancellationToken);
        if (allowedFlats is not null)
            payments = payments.Where(item =>
                allowedFlats.Contains((item.payment.FlatId, item.payment.PaymentDate))).ToList();
        var filteredPayments = payments.Where(item => workflows.InRange(item.payment.PaymentDate, filter)).ToList();
        var locations = await FlatLocationsAsync(
            societyId, filteredPayments.Select(item => item.payment.FlatId).Distinct().ToList(),
            cancellationToken);
        return filteredPayments.Select(item =>
        {
            var location = locations[item.payment.FlatId];
            return Row(
                ("paymentId", item.payment.Id.ToString("D")),
                ("buildingName", location.BuildingName),
                ("wingName", location.WingName),
                ("flatIdentifier", item.flat.Identifier),
                ("paymentDate", item.payment.PaymentDate.ToString("yyyy-MM-dd")),
                ("amount", workflows.Money(item.payment.Amount)),
                ("mode", item.payment.Mode),
                ("payerReference", item.payment.PayerReference),
                ("externalReference", item.payment.ExternalReference ?? ""),
                ("status", item.payment.Status.ToString()));
        }).ToList();
    }

    private async Task<List<Dictionary<string, string>>> OccupancyAsync(
        Guid societyId, ReportFilter filter, CancellationToken cancellationToken)
    {
        var today = IndiaToday();
        var asOf = filter.To ?? today;
        var from = filter.From ?? CivilDate.MinValue;
        var flats = await db.Flats.AsNoTracking()
            .Where(item => item.SocietyId == societyId).ToListAsync(cancellationToken);
        var locations = await FlatLocationsAsync(
            societyId, flats.Select(item => item.Id).ToList(), cancellationToken);
        var occupancies = await db.Occupancies.AsNoTracking()
            .Where(item => item.SocietyId == societyId &&
                item.MoveInDate <= asOf && (item.MoveOutDate == null || item.MoveOutDate >= from))
            .ToListAsync(cancellationToken);
        return flats.Select(flat =>
        {
            var location = locations[flat.Id];
            return Row(
                ("buildingName", location.BuildingName),
                ("wingName", location.WingName),
                ("flatIdentifier", flat.Identifier),
                ("type", flat.Type),
                ("area", flat.Area.ToString("0.####", CultureInfo.InvariantCulture)),
                ("occupancyStatus", flat.OccupancyStatus.ToString()),
                ("occupants", occupancies.Count(item => item.FlatId == flat.Id).ToString(
                    CultureInfo.InvariantCulture)),
                ("asOfDate", asOf.ToString("yyyy-MM-dd")));
        }).ToList();
    }

    private async Task<Dictionary<Guid, FlatLocation>> FlatLocationsAsync(
        Guid societyId, IReadOnlyCollection<Guid> flatIds, CancellationToken cancellationToken)
    {
        if (flatIds.Count == 0)
            return [];
        var rows = await (
            from flat in db.Flats.AsNoTracking()
            join floor in db.Floors.AsNoTracking() on flat.FloorId equals floor.Id
            join wing in db.Wings.AsNoTracking() on floor.WingId equals wing.Id
            join building in db.Buildings.AsNoTracking() on wing.BuildingId equals building.Id
            where flat.SocietyId == societyId && floor.SocietyId == societyId &&
                wing.SocietyId == societyId && building.SocietyId == societyId &&
                flatIds.Contains(flat.Id)
            select new { flat.Id, BuildingName = building.Name, WingName = wing.Name })
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(
            item => item.Id, item => new FlatLocation(item.BuildingName, item.WingName));
    }

    private async Task<HashSet<(Guid FlatId, CivilDate Date)>?> OwnerFlatScopeAsync(
        string userId, IReadOnlyList<string> roles, Guid societyId,
        IEnumerable<(Guid FlatId, CivilDate Date)> records, CancellationToken cancellationToken)
    {
        if (roles.Contains(SocietyRoleNames.SocietyAdministrator) ||
            roles.Contains(SocietyRoleNames.Treasurer))
            return null;
        var requested = records.Distinct().ToList();
        var ids = requested.Select(item => item.FlatId).Distinct().ToList();
        var residentIds = await db.Residents.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.UserId == userId &&
                item.Status == ResidentStatus.Active)
            .Select(item => item.Id).ToListAsync(cancellationToken);
        var assignments = await db.HouseholdAssignments.AsNoTracking()
            .Where(item => item.SocietyId == societyId && ids.Contains(item.FlatId) &&
                residentIds.Contains(item.PersonProfileId))
            .ToListAsync(cancellationToken);
        var scope = requested.Where(record => assignments.Any(assignment =>
                assignment.FlatId == record.FlatId &&
                assignment.EffectiveFrom <= record.Date &&
                (assignment.EffectiveUntil == null || assignment.EffectiveUntil >= record.Date)))
            .ToHashSet();
        return scope;
    }

    private static Dictionary<string, string> Row(params (string Key, string Value)[] fields) =>
        fields.ToDictionary(item => item.Key, item => item.Value, StringComparer.Ordinal);

    private sealed record FlatLocation(string BuildingName, string WingName);

    private sealed record AnnualMaintenanceCollection(
        List<Dictionary<string, string>> Rows,
        IReadOnlyList<ReportColumn> Columns,
        ReportFinancialYears FinancialYears,
        IReadOnlyList<ReportWorksheet> Worksheets);
}

public static class ReportPdfSerializer
{
    public static byte[] Serialize(string title, ReportPage report)
    {
        var header = string.Join(" | ", report.Columns.Select(column =>
            column.Label.PadRight(ColumnWidth(column))[..ColumnWidth(column)]));
        var dataPages = report.Items.Chunk(50).Select(items => items.ToList()).ToList();
        if (dataPages.Count == 0)
            dataPages.Add([]);
        var pages = dataPages.Select((items, pageIndex) =>
        {
            var lines = new List<string>
            {
                $"SMART SOCIETY - {title.ToUpperInvariant()} REPORT",
                $"Page {pageIndex + 1} of {dataPages.Count}; {report.Total} total",
                string.Empty,
                header
            };
            foreach (var item in items)
            {
                var fields = report.Columns.Select(column =>
                {
                    var value = item.GetValueOrDefault(column.Key) ?? "";
                    var padded = value.PadRight(ColumnWidth(column));
                    return padded[..ColumnWidth(column)];
                });
                lines.Add(string.Join(" | ", fields));
            }
            if (items.Count == 0)
                lines.Add("No records.");

            var content = new StringBuilder("BT\n/F1 7 Tf\n30 565 Td\n10 TL\n");
            foreach (var line in lines)
                content.Append('(').Append(Escape(PdfSafe(line))).Append(") Tj\nT*\n");
            content.Append("ET\n");
            return Encoding.ASCII.GetBytes(content.ToString());
        }).ToList();
        return BuildPdf(pages);
    }

    private static int ColumnWidth(ReportColumn column) =>
        Math.Max(8, Math.Min(24, Math.Max(column.Key.Length, column.Label.Length) + 2));

    private static byte[] BuildPdf(IReadOnlyList<byte[]> pages)
    {
        using var output = new MemoryStream();
        Write(output, "%PDF-1.4\n%\xE2\xE3\xCF\xD3\n");
        var objects = new List<byte[]>();
        var pageNumbers = Enumerable.Range(0, pages.Count).Select(index => 4 + index * 2).ToList();
        objects.Add(Encoding.ASCII.GetBytes("<< /Type /Catalog /Pages 2 0 R >>"));
        objects.Add(Encoding.ASCII.GetBytes(
            $"<< /Type /Pages /Kids [{string.Join(' ', pageNumbers.Select(number => $"{number} 0 R"))}] " +
            $"/Count {pages.Count} >>"));
        objects.Add(Encoding.ASCII.GetBytes("<< /Type /Font /Subtype /Type1 /BaseFont /Courier >>"));
        for (var index = 0; index < pages.Count; index++)
        {
            var pageNumber = pageNumbers[index];
            objects.Add(Encoding.ASCII.GetBytes(
                $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 842 595] " +
                $"/Resources << /Font << /F1 3 0 R >> >> /Contents {pageNumber + 1} 0 R >>"));
            objects.Add(Encoding.ASCII.GetBytes(
                $"<< /Length {pages[index].Length} >>\nstream\n").Concat(pages[index])
                .Concat(Encoding.ASCII.GetBytes("\nendstream")).ToArray());
        }
        var offsets = new List<long> { 0 };
        for (var index = 0; index < objects.Count; index++)
        {
            offsets.Add(output.Position);
            Write(output, $"{index + 1} 0 obj\n");
            output.Write(objects[index]);
            Write(output, "\nendobj\n");
        }
        var xrefOffset = output.Position;
        Write(output, $"xref\n0 {objects.Count + 1}\n0000000000 65535 f \n");
        foreach (var offset in offsets.Skip(1))
            Write(output, $"{offset:0000000000} 00000 n \n");
        Write(output, $"trailer\n<< /Size {objects.Count + 1} /Root 1 0 R >>\nstartxref\n{xrefOffset}\n%%EOF\n");
        return output.ToArray();
    }

    private static string PdfSafe(string value) =>
        new(value.Normalize(NormalizationForm.FormKC).Where(character =>
            character is >= ' ' and <= '~').ToArray());

    private static string Escape(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("(", "\\(", StringComparison.Ordinal)
            .Replace(")", "\\)", StringComparison.Ordinal);

    private static void Write(Stream stream, string value) =>
        stream.Write(Encoding.ASCII.GetBytes(value));
}

public static class XlsxReportSerializer
{
    public static byte[] Serialize(ReportPage report)
    {
        var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var worksheets = report.Worksheets is { Count: > 0 }
            ? report.Worksheets.Select((worksheet, index) => new Worksheet(
                NormalizeSheetName(worksheet.Name, index, usedNames), worksheet.Items)).ToList()
            : [new Worksheet(NormalizeSheetName("Report", 0, usedNames), report.Items)];

        using var output = new MemoryStream();
        using (var archive = new ZipArchive(output, ZipArchiveMode.Create, true))
        {
            var contentTypes = new StringBuilder(
                """<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>""");
            for (var index = 0; index < worksheets.Count; index++)
                contentTypes.Append("<Override PartName=\"/xl/worksheets/sheet")
                    .Append(index + 1)
                    .Append(".xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>");
            contentTypes.Append("</Types>");
            Write(archive, "[Content_Types].xml", contentTypes.ToString());
            Write(archive, "_rels/.rels",
                """<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/></Relationships>""");
            var workbook = new StringBuilder(
                """<?xml version="1.0" encoding="UTF-8" standalone="yes"?><workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets>""");
            var relationships = new StringBuilder(
                """<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">""");
            for (var index = 0; index < worksheets.Count; index++)
            {
                var sheetNumber = index + 1;
                workbook.Append("<sheet name=\"").Append(Xml(worksheets[index].Name))
                    .Append("\" sheetId=\"").Append(sheetNumber)
                    .Append("\" r:id=\"rId").Append(sheetNumber).Append("\"/>");
                relationships.Append("<Relationship Id=\"rId").Append(sheetNumber)
                    .Append("\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet")
                    .Append(sheetNumber).Append(".xml\"/>");
            }
            workbook.Append("</sheets></workbook>");
            relationships.Append("</Relationships>");
            Write(archive, "xl/workbook.xml", workbook.ToString());
            Write(archive, "xl/_rels/workbook.xml.rels", relationships.ToString());

            for (var index = 0; index < worksheets.Count; index++)
            {
                var worksheet = worksheets[index];
                var sheet = new StringBuilder(
                    """<?xml version="1.0" encoding="UTF-8" standalone="yes"?><worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><sheetData>""");
                var headerRow = 1;
                if (report.FinancialYears is { } financialYears)
                {
                    var yearLabel = financialYears.StartMonth == 1
                        ? financialYears.SelectedYear.ToString(CultureInfo.InvariantCulture)
                        : $"{financialYears.SelectedYear}-{(financialYears.SelectedYear + 1) % 100:00}";
                    AddRow(sheet, headerRow++, [
                        $"Annual Maintenance Collection Summary - YEAR {yearLabel} - {worksheet.Name}"
                    ]);
                }
                AddRow(sheet, headerRow, report.Columns.Select(column => column.Label));
                for (var rowIndex = 0; rowIndex < worksheet.Items.Count; rowIndex++)
                    AddRow(sheet, rowIndex + headerRow + 1, report.Columns.Select(column =>
                        worksheet.Items[rowIndex].GetValueOrDefault(column.Key) ?? ""));
                sheet.Append("</sheetData></worksheet>");
                Write(archive, $"xl/worksheets/sheet{index + 1}.xml", sheet.ToString());
            }
        }
        return output.ToArray();
    }

    private static string NormalizeSheetName(string value, int index, HashSet<string> usedNames)
    {
        var normalized = new string(value.Select(character =>
            "[]:*?/\\".Contains(character) ? '-' : character).ToArray()).Trim('\'');
        if (string.IsNullOrWhiteSpace(normalized))
            normalized = $"Sheet {index + 1}";
        normalized = normalized[..Math.Min(normalized.Length, 31)];
        var candidate = normalized;
        var suffix = 2;
        while (!usedNames.Add(candidate))
        {
            var suffixText = $" ({suffix++})";
            candidate = normalized[..Math.Min(normalized.Length, 31 - suffixText.Length)] + suffixText;
        }
        return candidate;
    }

    private static void AddRow(StringBuilder sheet, int row, IEnumerable<string> values)
    {
        sheet.Append("<row r=\"").Append(row).Append("\">");
        var column = 1;
        foreach (var value in values)
        {
            sheet.Append("<c r=\"").Append(ColumnName(column++)).Append(row)
                .Append("\" t=\"inlineStr\"><is><t xml:space=\"preserve\">")
                .Append(Xml(value)).Append("</t></is></c>");
        }
        sheet.Append("</row>");
    }

    private static string ColumnName(int index)
    {
        var value = "";
        while (index > 0)
        {
            index--;
            value = (char)('A' + index % 26) + value;
            index /= 26;
        }
        return value;
    }

    private static string Xml(string value) =>
        value.Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal)
            .Replace("\"", "&quot;", StringComparison.Ordinal)
            .Replace("'", "&apos;", StringComparison.Ordinal);

    private static void Write(ZipArchive archive, string path, string content)
    {
        var entry = archive.CreateEntry(path, CompressionLevel.Optimal);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        writer.Write(content);
    }

    private sealed record Worksheet(
        string Name, IReadOnlyList<Dictionary<string, string>> Items);
}

