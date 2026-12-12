using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SmartSociety.Application.Reports;
using SmartSociety.Application.Billing;
using SmartSociety.Domain.Billing;
using SmartSociety.Domain.Payments;
using SmartSociety.Domain.Residents;
using SmartSociety.Domain.Societies;
using SmartSociety.Infrastructure.Persistence;

namespace SmartSociety.Infrastructure.Reports;

public sealed class DashboardService(
    SocietyDbContext db, IPenaltyCalculator penalties, TimeProvider timeProvider) : IDashboardService
{
    public async Task<DashboardProjection> GetAsync(
        string userId, IReadOnlyList<string> roles, Guid societyId,
        CancellationToken cancellationToken)
    {
        if (roles.Contains(SocietyRoleNames.SocietyAdministrator))
            return await AdministratorAsync(societyId, cancellationToken);
        if (roles.Contains(SocietyRoleNames.Treasurer))
            return await TreasurerAsync(societyId, cancellationToken);
        if (roles.Contains(SocietyRoleNames.FlatOwner))
            return await OwnerAsync(userId, societyId, cancellationToken);
        throw new InvalidOperationException("No dashboard is available for the current role.");
    }

    private async Task<DashboardProjection> AdministratorAsync(
        Guid societyId, CancellationToken cancellationToken)
    {
        var flats = await db.Flats.AsNoTracking()
            .Where(item => item.SocietyId == societyId).ToListAsync(cancellationToken);
        var residentCount = await db.Residents.AsNoTracking()
            .CountAsync(item => item.SocietyId == societyId, cancellationToken);
        var invoices = await ActiveInvoiceLedgerAsync(societyId, null, cancellationToken);
        var collected = await db.Payments.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.Status == PaymentStatus.Recorded)
            .SumAsync(item => item.Amount, cancellationToken);
        var financials = await FinancialChartsAsync(societyId, cancellationToken);
        return new DashboardProjection(
            SocietyRoleNames.SocietyAdministrator,
            [
                Card("totalFlats", "Total flats", flats.Count, "number"),
                Card("occupiedFlats", "Occupied flats",
                    flats.Count(item => item.OccupancyStatus != FlatOccupancyStatus.Vacant), "number"),
                Card("vacantFlats", "Vacant flats",
                    flats.Count(item => item.OccupancyStatus == FlatOccupancyStatus.Vacant), "number"),
                Card("residentCount", "Residents", residentCount, "number"),
                Card("billedAmount", "Billed amount", Money(invoices.Sum(item => item.Billed)), "currency"),
                Card("collectedAmount", "Collected amount", Money(collected), "currency"),
                Card("originalOutstanding", "Original outstanding",
                    Money(invoices.Sum(item => item.OriginalOutstanding)), "currency"),
                Card("penaltyDue", "Runtime penalty due",
                    Money(invoices.Sum(item => item.PenaltyDue)), "currency"),
                Card("outstandingDues", "Total payable",
                    Money(invoices.Sum(item => item.Outstanding)), "currency")
            ],
            Financials: financials);
    }

    private async Task<DashboardProjection> TreasurerAsync(
        Guid societyId, CancellationToken cancellationToken)
    {
        var today = IndiaToday();
        var invoices = await ActiveInvoiceLedgerAsync(societyId, null, cancellationToken);
        var allDefaulters = invoices.Where(item => item.Outstanding > 0 && item.DueDate < today)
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
        var defaulterFlatIds = allDefaulters.Select(item => item.FlatId).ToList();
        var flatLocations = await (
            from flat in db.Flats.AsNoTracking()
            join floor in db.Floors.AsNoTracking() on flat.FloorId equals floor.Id
            join wing in db.Wings.AsNoTracking() on floor.WingId equals wing.Id
            join building in db.Buildings.AsNoTracking() on wing.BuildingId equals building.Id
            where flat.SocietyId == societyId && floor.SocietyId == societyId &&
                wing.SocietyId == societyId && building.SocietyId == societyId &&
                defaulterFlatIds.Contains(flat.Id)
            select new { flat.Id, BuildingName = building.Name, WingName = wing.Name })
            .ToListAsync(cancellationToken);
        var locationsByFlat = flatLocations.ToDictionary(
            item => item.Id, item => (item.BuildingName, item.WingName));
        var latestPayments = await db.Payments.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.Status == PaymentStatus.Recorded &&
                defaulterFlatIds.Contains(item.FlatId))
            .GroupBy(item => item.FlatId)
            .Select(group => new { FlatId = group.Key, PaymentDate = group.Max(item => item.PaymentDate) })
            .ToDictionaryAsync(item => item.FlatId, item => item.PaymentDate, cancellationToken);
        var defaulters = allDefaulters
            .Select(item =>
            {
                var lastPaid = latestPayments.GetValueOrDefault(item.FlatId);
                var location = locationsByFlat[item.FlatId];
                return new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["buildingName"] = location.BuildingName,
                    ["wingName"] = location.WingName,
                    ["flatIdentifier"] = item.FlatIdentifier,
                    ["outstanding"] = Money(item.Outstanding),
                    ["lastPaidMonthYear"] = lastPaid == default
                        ? "Never"
                        : lastPaid.ToString("MMMM yyyy", CultureInfo.InvariantCulture),
                    ["daysOverdue"] = item.OldestDue.DayNumber < today.DayNumber
                        ? (today.DayNumber - item.OldestDue.DayNumber).ToString(CultureInfo.InvariantCulture)
                        : "0"
                };
            })
            .ToList();
        var collected = await db.Payments.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.Status == PaymentStatus.Recorded)
            .SumAsync(item => item.Amount, cancellationToken);
        var financials = await FinancialChartsAsync(societyId, cancellationToken);
        return new DashboardProjection(
            SocietyRoleNames.Treasurer,
            [
                Card("billedAmount", "Billed amount", Money(invoices.Sum(item => item.Billed)), "currency"),
                Card("collectedAmount", "Collected amount", Money(collected), "currency"),
                Card("originalOutstanding", "Original outstanding",
                    Money(invoices.Sum(item => item.OriginalOutstanding)), "currency"),
                Card("penaltyDue", "Runtime penalty due",
                    Money(invoices.Sum(item => item.PenaltyDue)), "currency"),
                Card("outstandingDues", "Total payable",
                    Money(invoices.Sum(item => item.Outstanding)), "currency"),
                Card("defaulterFlats", "Defaulter flats", allDefaulters.Count, "number")
            ],
            defaulters,
            financials);
    }

    private async Task<DashboardFinancials> FinancialChartsAsync(
        Guid societyId, CancellationToken cancellationToken)
    {
        var financialYearDefinition = await db.Societies.AsNoTracking()
            .Where(item => item.Id == societyId)
            .Select(item => item.FinancialYearDefinition)
            .SingleAsync(cancellationToken);
        var financialYearStartMonth = GetFinancialYearStartMonth(financialYearDefinition);
        var currentFinancialYear = FinancialYearStartYear(IndiaToday(), financialYearStartMonth);
        var firstFinancialYear = currentFinancialYear - 4;
        var startDate = new DateOnly(firstFinancialYear, financialYearStartMonth, 1);
        var endExclusive = new DateOnly(currentFinancialYear + 1, financialYearStartMonth, 1);

        var invoiceTotals = await db.Invoices.AsNoTracking()
            .Where(item => item.SocietyId == societyId &&
                item.Status != InvoiceStatus.Cancelled &&
                item.DueDate >= startDate && item.DueDate < endExclusive)
            .GroupBy(item => new { item.DueDate.Year, item.DueDate.Month })
            .Select(group => new
            {
                group.Key.Year,
                group.Key.Month,
                Amount = group.Sum(item => item.Total)
            })
            .ToListAsync(cancellationToken);
        var invoicesByMonth = invoiceTotals.ToDictionary(
            item => new DateOnly(item.Year, item.Month, 1), item => item.Amount);

        var paymentTotals = await db.Payments.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.Status == PaymentStatus.Recorded &&
                item.PaymentDate >= startDate && item.PaymentDate < endExclusive)
            .GroupBy(item => new { item.PaymentDate.Year, item.PaymentDate.Month })
            .Select(group => new
            {
                group.Key.Year,
                group.Key.Month,
                Amount = group.Sum(item => item.Amount)
            })
            .ToListAsync(cancellationToken);
        var paymentsByMonth = paymentTotals.ToDictionary(
            item => new DateOnly(item.Year, item.Month, 1), item => item.Amount);

        var penaltyTotals = await (
            from settlement in db.PenaltySettlements.AsNoTracking()
            join payment in db.Payments.AsNoTracking()
                on new { settlement.PaymentId, settlement.SocietyId }
                equals new { PaymentId = payment.Id, payment.SocietyId }
            where settlement.SocietyId == societyId && settlement.ReversedAt == null &&
                payment.Status == PaymentStatus.Recorded &&
                settlement.SettlementDate >= startDate && settlement.SettlementDate < endExclusive
            group settlement by new
            {
                settlement.SettlementDate.Year,
                settlement.SettlementDate.Month
            } into penaltyGroup
            select new
            {
                penaltyGroup.Key.Year,
                penaltyGroup.Key.Month,
                Amount = penaltyGroup.Sum(item => item.Amount + item.TaxAmount)
            }).ToListAsync(cancellationToken);
        var penaltiesByMonth = penaltyTotals.ToDictionary(
            item => new DateOnly(item.Year, item.Month, 1), item => item.Amount);

        var availableFinancialYears = Enumerable.Range(firstFinancialYear, 5).ToList();
        var monthlyFinancials = new List<DashboardMonth>(availableFinancialYears.Count * 12);
        var yearlyFinancials = new List<DashboardYear>(availableFinancialYears.Count);

        foreach (var year in availableFinancialYears)
        {
            var financialYearStart = new DateOnly(year, financialYearStartMonth, 1);
            decimal invoicesGenerated = 0;
            decimal paymentsReceived = 0;
            decimal penaltyReceived = 0;
            for (var offset = 0; offset < 12; offset++)
            {
                var month = financialYearStart.AddMonths(offset);
                var invoiceAmount = invoicesByMonth.GetValueOrDefault(month);
                var paymentAmount = paymentsByMonth.GetValueOrDefault(month);
                var penaltyAmount = penaltiesByMonth.GetValueOrDefault(month);
                monthlyFinancials.Add(new DashboardMonth(
                    month.ToString("yyyy-MM", CultureInfo.InvariantCulture),
                    invoiceAmount, paymentAmount, penaltyAmount));
                invoicesGenerated += invoiceAmount;
                paymentsReceived += paymentAmount;
                penaltyReceived += penaltyAmount;
            }
            yearlyFinancials.Add(new DashboardYear(
                year, invoicesGenerated, paymentsReceived, penaltyReceived));
        }

        return new DashboardFinancials(
            financialYearStartMonth, currentFinancialYear, availableFinancialYears,
            monthlyFinancials, yearlyFinancials);
    }

    private static int GetFinancialYearStartMonth(string definition)
    {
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
        throw new InvalidOperationException(
            $"The society financial year definition '{definition}' must include a valid start month.");
    }

    private static int FinancialYearStartYear(DateOnly date, int startMonth) =>
        date.Month >= startMonth ? date.Year : date.Year - 1;

    private async Task<DashboardProjection> OwnerAsync(
        string userId, Guid societyId, CancellationToken cancellationToken)
    {
        var today = IndiaToday();
        var residentIds = await db.Residents.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.UserId == userId &&
                item.Status == ResidentStatus.Active)
            .Select(item => item.Id).ToListAsync(cancellationToken);
        var ownerships = await db.Ownerships.AsNoTracking()
            .Where(item => item.SocietyId == societyId && residentIds.Contains(item.ResidentId) &&
                item.EffectiveFrom <= today &&
                (item.EffectiveUntil == null || item.EffectiveUntil >= today))
            .ToListAsync(cancellationToken);
        var flatIds = ownerships.Select(item => item.FlatId).Distinct().ToList();
        var invoices = await ActiveInvoiceLedgerAsync(societyId, flatIds, cancellationToken);
        invoices = invoices.Where(invoice => ownerships.Any(ownership =>
            ownership.FlatId == invoice.FlatId &&
            ownership.EffectiveFrom <= invoice.IssueDate &&
            (ownership.EffectiveUntil == null || ownership.EffectiveUntil >= invoice.IssueDate))).ToList();
        var payments = await db.Payments.AsNoTracking()
            .Where(item => item.SocietyId == societyId && flatIds.Contains(item.FlatId))
            .OrderByDescending(item => item.PaymentDate).ThenByDescending(item => item.CreatedAt)
            .ToListAsync(cancellationToken);
        payments = payments.Where(payment => ownerships.Any(ownership =>
            ownership.FlatId == payment.FlatId &&
            ownership.EffectiveFrom <= payment.PaymentDate &&
            (ownership.EffectiveUntil == null || ownership.EffectiveUntil >= payment.PaymentDate)))
            .Take(10).ToList();
        var flatNames = await db.Flats.AsNoTracking()
            .Where(item => item.SocietyId == societyId && flatIds.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, item => item.Identifier, cancellationToken);
        var rows = payments.Select(payment => new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["paymentId"] = payment.Id.ToString("D"),
            ["flatIdentifier"] = flatNames.GetValueOrDefault(payment.FlatId, ""),
            ["paymentDate"] = payment.PaymentDate.ToString("yyyy-MM-dd"),
            ["amount"] = Money(payment.Amount),
            ["status"] = payment.Status.ToString()
        }).ToList();
        var paid = payments.Where(item => item.Status == PaymentStatus.Recorded)
            .Sum(item => item.Amount);
        return new DashboardProjection(
            SocietyRoleNames.FlatOwner,
            [
                Card("ownedFlats", "Linked flats", flatIds.Count, "number"),
                Card("originalOutstanding", "Original outstanding",
                    Money(invoices.Sum(item => item.OriginalOutstanding)), "currency"),
                Card("penaltyDue", "Runtime penalty due",
                    Money(invoices.Sum(item => item.PenaltyDue)), "currency"),
                Card("outstandingDues", "Total payable",
                    Money(invoices.Sum(item => item.Outstanding)), "currency"),
                Card("recentPayments", "Recent payment amount", Money(paid), "currency")
            ],
            rows);
    }

    private async Task<List<InvoiceLedger>> ActiveInvoiceLedgerAsync(
        Guid societyId, IReadOnlyList<Guid>? flatIds, CancellationToken cancellationToken)
    {
        var invoices = await db.Invoices.AsNoTracking()
            .Where(item => item.SocietyId == societyId &&
                item.Status != InvoiceStatus.Cancelled &&
                (flatIds == null || flatIds.Contains(item.FlatId)))
            .Join(db.Flats.AsNoTracking().Where(item => item.SocietyId == societyId),
                invoice => invoice.FlatId, flat => flat.Id,
                (invoice, flat) => new { invoice, flat }).ToListAsync(cancellationToken);
        var ids = invoices.Select(item => item.invoice.Id).ToList();
        var allocations = await db.PaymentAllocations.AsNoTracking()
            .Where(item => item.SocietyId == societyId && ids.Contains(item.InvoiceId))
            .GroupBy(item => item.InvoiceId)
            .Select(group => new { InvoiceId = group.Key, Amount = group.Sum(item => item.Amount) })
            .ToDictionaryAsync(item => item.InvoiceId, item => item.Amount, cancellationToken);
        var reversals = await db.FinancialAdjustmentAllocations.AsNoTracking()
            .Where(item => item.SocietyId == societyId && ids.Contains(item.InvoiceId))
            .GroupBy(item => item.InvoiceId)
            .Select(group => new { InvoiceId = group.Key, Amount = group.Sum(item => item.Amount) })
            .ToDictionaryAsync(item => item.InvoiceId, item => item.Amount, cancellationToken);
        var result = new List<InvoiceLedger>(invoices.Count);
        foreach (var item in invoices)
        {
            var originalOutstanding = item.invoice.Total -
                allocations.GetValueOrDefault(item.invoice.Id) -
                reversals.GetValueOrDefault(item.invoice.Id);
            var penalty = await penalties.ProjectAsync(
                societyId, item.invoice.Id, IndiaToday(), cancellationToken);
            result.Add(new InvoiceLedger(
                item.invoice.FlatId, item.flat.Identifier, item.invoice.IssueDate, item.invoice.DueDate,
                item.invoice.Total, originalOutstanding, penalty.Due,
                originalOutstanding + penalty.Due));
        }
        return result;
    }

    private DateOnly IndiaToday() =>
        DateOnly.FromDateTime(timeProvider.GetUtcNow().ToOffset(TimeSpan.FromHours(5.5)).DateTime);

    private static DashboardCard Card(string key, string label, int value, string kind) =>
        new(key, label, value.ToString(CultureInfo.InvariantCulture), kind);

    private static DashboardCard Card(string key, string label, string value, string kind) =>
        new(key, label, value, kind);

    private static string Money(decimal amount) =>
        amount.ToString("0.00", CultureInfo.InvariantCulture);

    private sealed record InvoiceLedger(
        Guid FlatId, string FlatIdentifier, DateOnly IssueDate, DateOnly DueDate,
        decimal Billed, decimal OriginalOutstanding, decimal PenaltyDue, decimal Outstanding);
}
