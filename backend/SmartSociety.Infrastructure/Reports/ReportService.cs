using System.Globalization;
using System.IO.Compression;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SmartSociety.Application.Reports;
using SmartSociety.Application.Billing;
using SmartSociety.Domain.Billing;
using SmartSociety.Domain.Payments;
using SmartSociety.Domain.Residents;
using SmartSociety.Domain.Societies;
using SmartSociety.Infrastructure.Persistence;

namespace SmartSociety.Infrastructure.Reports;

public sealed class ReportService(
    SocietyDbContext db, IPenaltyCalculator penalties, TimeProvider timeProvider) : IReportService
{
    private static readonly IReadOnlyDictionary<string, ReportColumn[]> Columns =
        new Dictionary<string, ReportColumn[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["collection"] =
            [
                new("buildingName", "Building"), new("wingName", "Wing"),
                new("flatIdentifier", "Flat"),
                new("paymentDate", "Payment date"), new("amount", "Amount"),
                new("mode", "Mode"), new("status", "Status")
            ],
            ["dues"] =
            [
                new("invoiceId", "Invoice ID"), new("buildingName", "Building"),
                new("wingName", "Wing"), new("flatIdentifier", "Flat"),
                new("issueDate", "Issue date"),
                new("dueDate", "Due date"), new("billed", "Billed"),
                new("collected", "Collected"), new("originalOutstanding", "Original outstanding"),
                new("penaltyDue", "Penalty due"), new("outstanding", "Total payable"),
                new("status", "Status")
            ],
            ["payment-history"] =
            [
                new("paymentId", "Payment ID"), new("buildingName", "Building"),
                new("wingName", "Wing"), new("flatIdentifier", "Flat"),
                new("paymentDate", "Payment date"),
                new("amount", "Amount"), new("mode", "Mode"),
                new("payerReference", "Payer"), new("externalReference", "Reference"),
                new("status", "Status")
            ],
            ["occupancy"] =
            [
                new("buildingName", "Building"), new("wingName", "Wing"),
                new("flatIdentifier", "Flat"),
                new("type", "Type"), new("area", "Area"),
                new("occupancyStatus", "Occupancy status"),
                new("occupants", "Occupants"), new("asOfDate", "As of")
            ],
            ["defaulters"] =
            [
                new("buildingName", "Building"), new("wingName", "Wing"),
                new("flatIdentifier", "Flat"), new("outstanding", "Total pending amount"),
                new("lastPaidMonthYear", "Last paid"), new("daysOverdue", "Days overdue")
            ],
            ["annual-maintenance-collection"] =
            [
                new("flatIdentifier", "Flat")
            ]
        };

    public async Task<ReportPage> GetAsync(
        string userId, IReadOnlyList<string> roles, Guid societyId, ReportFilter filter,
        CancellationToken cancellationToken)
    {
        Validate(filter);
        EnsureReportAccess(roles, filter.ReportType);
        IReadOnlyList<ReportColumn> columns = Columns[filter.ReportType];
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
        var sorted = SortRows(rows, CanonicalSortKey(filter), filter.Direction);
        var total = sorted.Count;
        var page = sorted.Skip(CheckedOffset(filter.Page, filter.PageSize))
            .Take(filter.PageSize).ToList();
        return new ReportPage(
            page, columns, filter.Page, filter.PageSize, total, financialYears);
    }

    public async Task<ReportExport> ExportAsync(
        string userId, IReadOnlyList<string> roles, Guid societyId, ReportFilter filter,
        string format, CancellationToken cancellationToken)
    {
        if (!string.Equals(format, "pdf", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(format, "xlsx", StringComparison.OrdinalIgnoreCase))
            throw new ReportValidationException("Format must be pdf or xlsx.");
        var isAnnualMaintenanceCollection = string.Equals(
            filter.ReportType, "annual-maintenance-collection", StringComparison.OrdinalIgnoreCase);
        if (isAnnualMaintenanceCollection &&
            string.Equals(format, "pdf", StringComparison.OrdinalIgnoreCase))
            throw new ReportValidationException(
                "Annual maintenance collection summary is available as Excel only.");
        ReportPage report;
        if (string.Equals(filter.ReportType, "defaulters", StringComparison.OrdinalIgnoreCase))
        {
            Validate(filter);
            EnsureReportAccess(roles, filter.ReportType);
            var rows = SortRows(
                await DefaultersAsync(societyId, cancellationToken),
                CanonicalSortKey(filter), filter.Direction);
            report = new ReportPage(rows, Columns[filter.ReportType], 1, Math.Max(1, rows.Count), rows.Count);
        }
        else if (isAnnualMaintenanceCollection)
        {
            Validate(filter);
            EnsureReportAccess(roles, filter.ReportType);
            var summary = await AnnualMaintenanceCollectionAsync(
                societyId, filter.FinancialYear, cancellationToken);
            var rows = SortRows(summary.Rows, CanonicalSortKey(filter), filter.Direction);
            report = new ReportPage(
                rows, summary.Columns, 1, Math.Max(1, rows.Count), rows.Count,
                summary.FinancialYears, summary.Worksheets);
        }
        else
        {
            report = await GetAsync(userId, roles, societyId, filter, cancellationToken);
        }
        var extension = format.ToLowerInvariant();
        var content = extension == "pdf"
            ? ReportPdfSerializer.Serialize(filter.ReportType, report)
            : XlsxReportSerializer.Serialize(report);
        return new ReportExport(
            extension == "pdf"
                ? "application/pdf"
                : "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"{filter.ReportType}-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}.{extension}",
            content);
    }

    private async Task<AnnualMaintenanceCollection> AnnualMaintenanceCollectionAsync(
        Guid societyId, int? requestedFinancialYear, CancellationToken cancellationToken)
    {
        var definition = await db.Societies.AsNoTracking()
            .Where(item => item.Id == societyId)
            .Select(item => item.FinancialYearDefinition)
            .SingleAsync(cancellationToken);
        var startMonth = FinancialYearStartMonth(definition);
        var today = IndiaToday();
        var currentFinancialYear = FinancialYearStartYear(today, startMonth);
        var firstPaymentDate = await db.Payments.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.Status == PaymentStatus.Recorded)
            .OrderBy(item => item.PaymentDate)
            .Select(item => (DateOnly?)item.PaymentDate)
            .FirstOrDefaultAsync(cancellationToken);
        var firstFinancialYear = firstPaymentDate is null
            ? currentFinancialYear
            : Math.Min(currentFinancialYear, FinancialYearStartYear(firstPaymentDate.Value, startMonth));
        var availableYears = Enumerable.Range(
            firstFinancialYear, currentFinancialYear - firstFinancialYear + 1).ToList();
        var selectedFinancialYear = requestedFinancialYear ?? currentFinancialYear;
        if (!availableYears.Contains(selectedFinancialYear))
            throw new ReportValidationException("The selected financial year is not available.");

        var yearStart = new DateOnly(selectedFinancialYear, startMonth, 1);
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
            from ownership in db.Ownerships.AsNoTracking()
            join resident in db.Residents.AsNoTracking()
                on new { ownership.ResidentId, ownership.SocietyId }
                equals new { ResidentId = resident.Id, resident.SocietyId }
            where ownership.SocietyId == societyId && ownership.EffectiveFrom <= today &&
                (ownership.EffectiveUntil == null || ownership.EffectiveUntil >= today) &&
                resident.Status == ResidentStatus.Active
            select new { ownership.FlatId, resident.FullName })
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
                fields.Add((MonthColumnKey(month.Month), amount == 0 ? "" : Money(amount)));
            }
            fields.Add(("total", Money(total)));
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
                var sheetRows = SortRows(group.ToList(), "flatIdentifier", "asc");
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
                    totalFields.Add((column.Key, Money(monthTotals[column.Key])));
                totalFields.Add(("total", Money(monthTotals.Values.Sum())));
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
        var overdueItems = new List<(Guid FlatId, string FlatIdentifier, DateOnly DueDate, decimal Outstanding)>();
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
                ("outstanding", Money(item.Outstanding)),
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
        var filteredRows = rows.Where(item => InRange(item.payment.PaymentDate, filter)).ToList();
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
                ("amount", Money(item.payment.Amount)),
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
        foreach (var item in invoices.Where(item => InRange(item.invoice.IssueDate, filter)))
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
                ("billed", Money(item.invoice.Total)),
                ("collected", Money(collected)),
                ("originalOutstanding", Money(originalOutstanding)),
                ("penaltyDue", Money(penalty.Due)),
                ("outstanding", Money(outstanding)),
                ("status", item.invoice.Status.ToString())));
        }
        return dueRows;
    }

    private DateOnly IndiaToday() =>
        DateOnly.FromDateTime(timeProvider.GetUtcNow().ToOffset(TimeSpan.FromHours(5.5)).DateTime);

    private static int FinancialYearStartMonth(string definition)
    {
        if (string.IsNullOrWhiteSpace(definition))
            throw new ReportValidationException("The society financial year definition is empty.");
        var dateTimeFormat = CultureInfo.InvariantCulture.DateTimeFormat;
        var tokens = definition.Split(
            ['-', '/', ' ', '–', '—', ':', ','],
            StringSplitOptions.RemoveEmptyEntries);
        foreach (var token in tokens)
        {
            for (var month = 1; month <= 12; month++)
            {
                if (token.Equals(dateTimeFormat.GetMonthName(month), StringComparison.OrdinalIgnoreCase) ||
                    token.Equals(dateTimeFormat.GetAbbreviatedMonthName(month), StringComparison.OrdinalIgnoreCase))
                    return month;
            }
        }
        throw new ReportValidationException(
            $"The society financial year definition '{definition}' must include a valid start month.");
    }

    private static int FinancialYearStartYear(DateOnly date, int startMonth) =>
        date.Month >= startMonth ? date.Year : date.Year - 1;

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
        var filteredPayments = payments.Where(item => InRange(item.payment.PaymentDate, filter)).ToList();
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
                ("amount", Money(item.payment.Amount)),
                ("mode", item.payment.Mode),
                ("payerReference", item.payment.PayerReference),
                ("externalReference", item.payment.ExternalReference ?? ""),
                ("status", item.payment.Status.ToString()));
        }).ToList();
    }

    private async Task<List<Dictionary<string, string>>> OccupancyAsync(
        Guid societyId, ReportFilter filter, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(5.5).Date);
        var asOf = filter.To ?? today;
        var from = filter.From ?? DateOnly.MinValue;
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

    private async Task<HashSet<(Guid FlatId, DateOnly Date)>?> OwnerFlatScopeAsync(
        string userId, IReadOnlyList<string> roles, Guid societyId,
        IEnumerable<(Guid FlatId, DateOnly Date)> records, CancellationToken cancellationToken)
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
        var ownerships = await db.Ownerships.AsNoTracking()
            .Where(item => item.SocietyId == societyId && ids.Contains(item.FlatId) &&
                residentIds.Contains(item.ResidentId))
            .ToListAsync(cancellationToken);
        var scope = requested.Where(record => ownerships.Any(ownership =>
                ownership.FlatId == record.FlatId &&
                ownership.EffectiveFrom <= record.Date &&
                (ownership.EffectiveUntil == null || ownership.EffectiveUntil >= record.Date)))
            .ToHashSet();
        return scope;
    }

    private static void EnsureReportAccess(IReadOnlyList<string> roles, string reportType)
    {
        if (roles.Contains(SocietyRoleNames.SocietyAdministrator) ||
            roles.Contains(SocietyRoleNames.Treasurer))
            return;
        throw new ReportAuthorizationException("This report is not available for the current role.");
    }

    private static void Validate(ReportFilter filter)
    {
        if (!Columns.ContainsKey(filter.ReportType))
            throw new ReportValidationException(
                "Report type must be collection, dues, payment-history, occupancy, defaulters, or annual-maintenance-collection.");
        if (filter.From is not null && filter.To is not null && filter.From > filter.To)
            throw new ReportValidationException("The from date cannot be after the to date.");
        if (filter.Page < 1 || filter.PageSize is < 1 or > 100)
            throw new ReportValidationException("Invalid pagination.");
        if (!Columns[filter.ReportType].Any(column =>
                string.Equals(column.Key, filter.Sort, StringComparison.OrdinalIgnoreCase)))
            throw new ReportValidationException($"Sort is invalid for the {filter.ReportType} report.");
        if (filter.Direction is not ("asc" or "desc"))
            throw new ReportValidationException("Direction must be asc or desc.");
    }

    private static string CanonicalSortKey(ReportFilter filter) =>
        Columns[filter.ReportType]
            .Single(column => string.Equals(
                column.Key, filter.Sort, StringComparison.OrdinalIgnoreCase))
            .Key;

    private static List<Dictionary<string, string>> SortRows(
        List<Dictionary<string, string>> rows, string sort, string direction)
    {
        var ordered = direction == "desc"
            ? rows.OrderByDescending(row => SortValue(row[sort]))
            : rows.OrderBy(row => SortValue(row[sort]));
        return ordered.ThenBy(row => row.Values.FirstOrDefault() ?? "").ToList();
    }

    private static object SortValue(string value) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var date) ? date :
        decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture,
            out var number) ? number : value;

    private static bool InRange(DateOnly value, ReportFilter filter) =>
        (filter.From is null || value >= filter.From) &&
        (filter.To is null || value <= filter.To);

    private static int CheckedOffset(int page, int pageSize)
    {
        var offset = ((long)page - 1) * pageSize;
        return offset > int.MaxValue
            ? throw new ReportValidationException("The requested page is too large.")
            : (int)offset;
    }

    private static string Money(decimal amount) =>
        amount.ToString("0.00", CultureInfo.InvariantCulture);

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
