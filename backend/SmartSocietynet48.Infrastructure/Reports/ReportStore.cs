using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using SmartSociety.Application.Billing;
using SmartSociety.Application.Infrastructure;
using SmartSociety.Application.Reports;
using SmartSociety.Application.Stores;
using SmartSocietynet48.Infrastructure.Persistence;

namespace SmartSocietynet48.Infrastructure.Reports
{
    public sealed class ReportStore : IReportExportStore, IReportService, IDashboardService
    {
        private readonly DatabaseScope _database;
        private readonly IClock _clock;
        private readonly ReportWorkflows _workflows;
        private readonly IPenaltyCalculator _penalties;

        public ReportStore(
            DatabaseScope database, IClock clock, ReportWorkflows workflows,
            IPenaltyCalculator penalties)
        {
            _database = database ?? throw new ArgumentNullException(nameof(database));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _workflows = workflows ?? throw new ArgumentNullException(nameof(workflows));
            _penalties = penalties ?? throw new ArgumentNullException(nameof(penalties));
        }

        public async Task<ReportPage> ReadAsync(
            string actorId, IReadOnlyList<string> roles, Guid societyId,
            ReportFilter filter, CancellationToken cancellationToken)
        {
            return await BuildReportAsync(
                actorId, roles, societyId, filter, cancellationToken);
        }

        public async Task<ReportExport> ExportAsync(
            string actorId, IReadOnlyList<string> roles, Guid societyId,
            ReportFilter filter, string format, CancellationToken cancellationToken)
        {
            var output = _workflows.ValidateExport(filter, format);
            ReportPage page;
            if (string.Equals(
                    filter.ReportType, "defaulters",
                    StringComparison.OrdinalIgnoreCase))
            {
                _workflows.Validate(filter);
                _workflows.EnsureAccess(roles, filter.ReportType);
                var defaulters = _workflows.SortRows(
                    await DefaultersAsync(societyId, cancellationToken),
                    _workflows.CanonicalSortKey(filter), filter.Direction);
                page = new ReportPage(
                    defaulters, _workflows.GetColumns(filter.ReportType),
                    1, Math.Max(1, defaulters.Count), defaulters.Count);
            }
            else if (string.Equals(
                         filter.ReportType, "annual-maintenance-collection",
                         StringComparison.OrdinalIgnoreCase))
            {
                _workflows.Validate(filter);
                _workflows.EnsureAccess(roles, filter.ReportType);
                var annual = await AnnualMaintenanceCollectionAsync(
                    societyId, filter.FinancialYear, cancellationToken);
                var annualRows = _workflows.SortRows(
                    annual.Rows, _workflows.CanonicalSortKey(filter),
                    filter.Direction);
                page = new ReportPage(
                    annualRows, annual.Columns, 1,
                    Math.Max(1, annualRows.Count), annualRows.Count,
                    annual.FinancialYears, annual.Worksheets);
            }
            else
            {
                page = await BuildReportAsync(
                    actorId, roles, societyId, filter, cancellationToken);
            }
            if (output.Extension == "pdf")
            {
                return new ReportExport(
                    output.ContentType,
                    filter.ReportType + "-" +
                    _clock.UtcNow.ToString("yyyyMMddHHmmss") + ".pdf",
                    SimplePdfSerializer.Create(filter.ReportType, page));
            }
            return new ReportExport(
                output.ContentType,
                filter.ReportType + "-" +
                _clock.UtcNow.ToString("yyyyMMddHHmmss") + ".xlsx",
                SimpleXlsxSerializer.Create(page));
        }

        public async Task<ReportPage> GetAsync(
            string userId, IReadOnlyList<string> roles, Guid societyId,
            ReportFilter filter, CancellationToken cancellationToken)
        {
            return await BuildReportAsync(
                userId, roles, societyId, filter, cancellationToken);
        }

        public async Task<DashboardProjection> GetAsync(
            string userId, IReadOnlyList<string> roles, Guid societyId,
            CancellationToken cancellationToken)
        {
            var role = _workflows.ResolveDashboardRole(roles);
            if (role == SmartSociety.Domain.Societies.SocietyRoleNames.FlatOwner)
                return await OwnerDashboardAsync(
                    userId, societyId, cancellationToken);
            if (role == SmartSociety.Domain.Societies.SocietyRoleNames.Treasurer)
                return await TreasurerDashboardAsync(
                    societyId, cancellationToken);
            return await AdministratorDashboardAsync(
                societyId, cancellationToken);
        }

        private async Task<DashboardProjection> AdministratorDashboardAsync(
            Guid societyId, CancellationToken cancellationToken)
        {
            var flats = await _database.QueryAsync<FlatSummaryRow>(
                @"SELECT ""Id"", ""OccupancyStatus""
                  FROM ""Flats"" WHERE ""SocietyId"" = @SocietyId",
                new { SocietyId = societyId }, cancellationToken);
            var residents = await _database.ExecuteScalarAsync<int>(
                @"SELECT COUNT(*) FROM ""Residents"" WHERE ""SocietyId"" = @SocietyId",
                new { SocietyId = societyId }, cancellationToken);
            var invoices = await ActiveInvoiceLedgerAsync(
                societyId, null, cancellationToken);
            var collected = await _database.ExecuteScalarAsync<decimal?>(
                @"SELECT COALESCE(SUM(""Amount""), 0) FROM ""Payments""
                  WHERE ""SocietyId"" = @SocietyId AND ""Status"" = 'Recorded'",
                new { SocietyId = societyId }, cancellationToken) ?? 0;
            return new DashboardProjection(
                SmartSociety.Domain.Societies.SocietyRoleNames.SocietyAdministrator,
                new[]
                {
                    Number("totalFlats", "Total flats", flats.Count),
                    Number("occupiedFlats", "Occupied flats",
                        flats.Count(item => item.OccupancyStatus != "Vacant")),
                    Number("vacantFlats", "Vacant flats",
                        flats.Count(item => item.OccupancyStatus == "Vacant")),
                    Number("residentCount", "Residents", residents),
                    Currency("billedAmount", "Billed amount",
                        invoices.Sum(item => item.Billed)),
                    Currency("collectedAmount", "Collected amount", collected),
                    Currency("originalOutstanding", "Original outstanding",
                        invoices.Sum(item => item.OriginalOutstanding)),
                    Currency("penaltyDue", "Runtime penalty due",
                        invoices.Sum(item => item.PenaltyDue)),
                    Currency("outstandingDues", "Total payable",
                        invoices.Sum(item => item.Outstanding))
                },
                Financials: await FinancialChartsAsync(
                    societyId, cancellationToken));
        }

        private async Task<DashboardProjection> TreasurerDashboardAsync(
            Guid societyId, CancellationToken cancellationToken)
        {
            var today = _clock.IndiaToday();
            var invoices = await ActiveInvoiceLedgerAsync(
                societyId, null, cancellationToken);
            var defaulters = await DefaultersFromLedgerAsync(
                societyId, invoices, today, cancellationToken);
            var collected = await _database.ExecuteScalarAsync<decimal?>(
                @"SELECT COALESCE(SUM(""Amount""), 0) FROM ""Payments""
                  WHERE ""SocietyId"" = @SocietyId AND ""Status"" = 'Recorded'",
                new { SocietyId = societyId }, cancellationToken) ?? 0;
            return new DashboardProjection(
                SmartSociety.Domain.Societies.SocietyRoleNames.Treasurer,
                new[]
                {
                    Currency("billedAmount", "Billed amount",
                        invoices.Sum(item => item.Billed)),
                    Currency("collectedAmount", "Collected amount", collected),
                    Currency("originalOutstanding", "Original outstanding",
                        invoices.Sum(item => item.OriginalOutstanding)),
                    Currency("penaltyDue", "Runtime penalty due",
                        invoices.Sum(item => item.PenaltyDue)),
                    Currency("outstandingDues", "Total payable",
                        invoices.Sum(item => item.Outstanding)),
                    Number("defaulterFlats", "Defaulter flats", defaulters.Count)
                },
                defaulters,
                await FinancialChartsAsync(societyId, cancellationToken));
        }

        private async Task<DashboardProjection> OwnerDashboardAsync(
            string userId, Guid societyId, CancellationToken cancellationToken)
        {
            var today = _clock.IndiaToday();
            var ownerships = await _database.QueryAsync<OwnershipScopeRow>(
                @"SELECT o.""FlatId"", o.""EffectiveFrom"", o.""EffectiveUntil""
                  FROM ""Ownerships"" o
                  JOIN ""Residents"" r ON r.""Id"" = o.""ResidentId""
                    AND r.""SocietyId"" = o.""SocietyId""
                  WHERE o.""SocietyId"" = @SocietyId AND r.""UserId"" = @UserId
                    AND r.""Status"" = 'Active' AND o.""EffectiveFrom"" <= @Today
                    AND (o.""EffectiveUntil"" IS NULL OR o.""EffectiveUntil"" >= @Today)",
                new { SocietyId = societyId, UserId = Guid.Parse(userId), Today = today },
                cancellationToken);
            var flatIds = ownerships.Select(item => item.FlatId).Distinct().ToList();
            var invoices = (await ActiveInvoiceLedgerAsync(
                societyId, flatIds, cancellationToken))
                .Where(invoice => ownerships.Any(ownership =>
                    ownership.FlatId == invoice.FlatId &&
                    CivilDate.FromDateTime(ownership.EffectiveFrom) <=
                        invoice.IssueDate &&
                    (!ownership.EffectiveUntil.HasValue ||
                     CivilDate.FromDateTime(ownership.EffectiveUntil.Value) >=
                        invoice.IssueDate)))
                .ToList();
            var payments = await _database.QueryAsync<OwnerPaymentRow>(
                @"SELECT p.""Id"", p.""FlatId"", f.""Identifier"" AS ""FlatIdentifier"",
                         p.""PaymentDate"", p.""Amount"", p.""Status"", p.""CreatedAt""
                  FROM ""Payments"" p
                  JOIN ""Flats"" f ON f.""Id"" = p.""FlatId""
                    AND f.""SocietyId"" = p.""SocietyId""
                  WHERE p.""SocietyId"" = @SocietyId
                  ORDER BY p.""PaymentDate"" DESC, p.""CreatedAt"" DESC, p.""Id""",
                new { SocietyId = societyId }, cancellationToken);
            var scopedPayments = payments.Where(payment =>
                ownerships.Any(ownership =>
                    ownership.FlatId == payment.FlatId &&
                    CivilDate.FromDateTime(ownership.EffectiveFrom) <=
                        CivilDate.FromDateTime(payment.PaymentDate) &&
                    (!ownership.EffectiveUntil.HasValue ||
                     CivilDate.FromDateTime(ownership.EffectiveUntil.Value) >=
                        CivilDate.FromDateTime(payment.PaymentDate))))
                .Take(10).ToList();
            var rows = scopedPayments.Select(payment => Row(
                ("paymentId", payment.Id.ToString("D")),
                ("flatIdentifier", payment.FlatIdentifier),
                ("paymentDate", CivilDate.FromDateTime(payment.PaymentDate).ToString()),
                ("amount", Money(payment.Amount)),
                ("status", payment.Status))).ToList();
            return new DashboardProjection(
                SmartSociety.Domain.Societies.SocietyRoleNames.FlatOwner,
                new[]
                {
                    Number("ownedFlats", "Linked flats", flatIds.Count),
                    Currency("originalOutstanding", "Original outstanding",
                        invoices.Sum(item => item.OriginalOutstanding)),
                    Currency("penaltyDue", "Runtime penalty due",
                        invoices.Sum(item => item.PenaltyDue)),
                    Currency("outstandingDues", "Total payable",
                        invoices.Sum(item => item.Outstanding)),
                    Currency("recentPayments", "Recent payment amount",
                        scopedPayments.Where(item => item.Status == "Recorded")
                            .Sum(item => item.Amount))
                },
                rows);
        }

        private async Task<ReportPage> BuildReportAsync(
            string actorId, IReadOnlyList<string> roles, Guid societyId,
            ReportFilter filter, CancellationToken cancellationToken)
        {
            _workflows.EnsureAccess(roles, filter.ReportType);
            _workflows.Validate(filter);
            if (string.Equals(
                    filter.ReportType, "annual-maintenance-collection",
                    StringComparison.OrdinalIgnoreCase))
            {
                var annual = await AnnualMaintenanceCollectionAsync(
                    societyId, filter.FinancialYear, cancellationToken);
                var annualRows = _workflows.SortRows(
                    annual.Rows, _workflows.CanonicalSortKey(filter),
                    filter.Direction);
                var annualItems = annualRows.Skip(
                    _workflows.CheckedOffset(filter.Page, filter.PageSize))
                    .Take(filter.PageSize).ToList();
                return new ReportPage(
                    annualItems, annual.Columns, filter.Page, filter.PageSize,
                    annualRows.Count, annual.FinancialYears, annual.Worksheets);
            }
            var columns = _workflows.GetColumns(filter.ReportType);
            var rows = await LoadRowsAsync(societyId, filter, cancellationToken);
            var sort = _workflows.CanonicalSortKey(filter);
            rows = _workflows.SortRows(rows, sort, filter.Direction);
            var total = rows.Count;
            var offset = _workflows.CheckedOffset(filter.Page, filter.PageSize);
            var items = rows.Skip(offset).Take(filter.PageSize).ToList();
            return new ReportPage(
                items, columns, filter.Page, filter.PageSize, total);
        }

        private async Task<List<Dictionary<string, string>>> LoadRowsAsync(
            Guid societyId, ReportFilter filter, CancellationToken cancellationToken)
        {
            var rows = new List<Dictionary<string, string>>();
            switch (filter.ReportType)
            {
                case "collection":
                    foreach (var row in await _database.QueryAsync<CollectionRow>(
                        @"SELECT b.""Name"" AS ""BuildingName"", w.""Name"" AS ""WingName"",
                                 f.""Identifier"" AS ""FlatIdentifier"", p.""PaymentDate"",
                                 p.""Amount"", p.""Mode"", p.""Status""
                          FROM ""Payments"" p
                          JOIN ""Flats"" f ON f.""Id"" = p.""FlatId"" AND f.""SocietyId"" = p.""SocietyId""
                          JOIN ""Floors"" fl ON fl.""Id"" = f.""FloorId"" AND fl.""SocietyId"" = f.""SocietyId""
                          JOIN ""Wings"" w ON w.""Id"" = fl.""WingId"" AND w.""SocietyId"" = f.""SocietyId""
                          JOIN ""Buildings"" b ON b.""Id"" = w.""BuildingId"" AND b.""SocietyId"" = f.""SocietyId""
                          WHERE p.""SocietyId"" = @SocietyId
                            AND p.""Status"" = 'Recorded'",
                        new { SocietyId = societyId }, cancellationToken))
                    {
                        var date = CivilDate.FromDateTime(row.PaymentDate);
                        if (_workflows.InRange(date, filter))
                            rows.Add(Row(
                                ("buildingName", row.BuildingName),
                                ("wingName", row.WingName),
                                ("flatIdentifier", row.FlatIdentifier),
                                ("paymentDate", date.ToString()),
                                ("amount", Money(row.Amount)),
                                ("mode", row.Mode),
                                ("status", row.Status)));
                    }
                    break;
                case "payment-history":
                    foreach (var row in await _database.QueryAsync<PaymentHistoryRow>(
                        @"SELECT LOWER(CONVERT(nvarchar(36), p.""Id"")) AS ""PaymentId"", b.""Name"" AS ""BuildingName"",
                                 w.""Name"" AS ""WingName"", f.""Identifier"" AS ""FlatIdentifier"",
                                 p.""PaymentDate"", p.""Amount"", p.""Mode"",
                                 p.""PayerReference"", COALESCE(p.""ExternalReference"", '') AS ""ExternalReference"",
                                 p.""Status""
                          FROM ""Payments"" p
                          JOIN ""Flats"" f ON f.""Id"" = p.""FlatId"" AND f.""SocietyId"" = p.""SocietyId""
                          JOIN ""Floors"" fl ON fl.""Id"" = f.""FloorId"" AND fl.""SocietyId"" = f.""SocietyId""
                          JOIN ""Wings"" w ON w.""Id"" = fl.""WingId"" AND w.""SocietyId"" = f.""SocietyId""
                          JOIN ""Buildings"" b ON b.""Id"" = w.""BuildingId"" AND b.""SocietyId"" = f.""SocietyId""
                          WHERE p.""SocietyId"" = @SocietyId",
                        new { SocietyId = societyId }, cancellationToken))
                    {
                        var date = CivilDate.FromDateTime(row.PaymentDate);
                        if (_workflows.InRange(date, filter))
                            rows.Add(Row(
                                ("paymentId", row.PaymentId),
                                ("buildingName", row.BuildingName),
                                ("wingName", row.WingName),
                                ("flatIdentifier", row.FlatIdentifier),
                                ("paymentDate", date.ToString()),
                                ("amount", Money(row.Amount)),
                                ("mode", row.Mode),
                                ("payerReference", row.PayerReference),
                                ("externalReference", row.ExternalReference),
                                ("status", row.Status)));
                    }
                    break;
                case "occupancy":
                    var asOf = filter.To ?? _clock.IndiaToday();
                    var from = filter.From ?? CivilDate.MinValue;
                    foreach (var row in await _database.QueryAsync<OccupancyRow>(
                        @"SELECT b.""Name"" AS ""BuildingName"", w.""Name"" AS ""WingName"",
                                 f.""Identifier"" AS ""FlatIdentifier"", f.""Type"", f.""Area"",
                                 f.""OccupancyStatus"", COUNT(o.""Id"") AS ""Occupants""
                          FROM ""Flats"" f
                          JOIN ""Floors"" fl ON fl.""Id"" = f.""FloorId"" AND fl.""SocietyId"" = f.""SocietyId""
                          JOIN ""Wings"" w ON w.""Id"" = fl.""WingId"" AND w.""SocietyId"" = f.""SocietyId""
                          JOIN ""Buildings"" b ON b.""Id"" = w.""BuildingId"" AND b.""SocietyId"" = f.""SocietyId""
                          LEFT JOIN ""Occupancies"" o ON o.""FlatId"" = f.""Id"" AND o.""SocietyId"" = f.""SocietyId""
                            AND o.""MoveInDate"" <= @AsOf
                            AND (o.""MoveOutDate"" IS NULL OR o.""MoveOutDate"" >= @From)
                          WHERE f.""SocietyId"" = @SocietyId
                          GROUP BY b.""Name"", DATALENGTH(b.""Name""),
                                   w.""Name"", DATALENGTH(w.""Name""),
                                   f.""Identifier"", DATALENGTH(f.""Identifier""),
                                   f.""Type"", DATALENGTH(f.""Type""), f.""Area"",
                                   f.""OccupancyStatus"", DATALENGTH(f.""OccupancyStatus"")",
                        new { SocietyId = societyId, AsOf = asOf, From = from },
                        cancellationToken))
                        rows.Add(Row(
                            ("buildingName", row.BuildingName),
                            ("wingName", row.WingName),
                            ("flatIdentifier", row.FlatIdentifier),
                            ("type", row.Type),
                            ("area", row.Area.ToString(
                                "0.####", CultureInfo.InvariantCulture)),
                            ("occupancyStatus", row.OccupancyStatus),
                            ("occupants", row.Occupants.ToString(
                                CultureInfo.InvariantCulture)),
                            ("asOfDate", asOf.ToString())));
                    break;
                case "dues":
                    rows.AddRange(await DuesAsync(
                        societyId, filter, cancellationToken));
                    break;
                case "defaulters":
                    rows.AddRange(await DefaultersAsync(
                        societyId, cancellationToken));
                    break;
                case "annual-maintenance-collection":
                    break;
                default:
                    throw new ReportValidationException("Unsupported report type.");
            }
            return rows;
        }

        private async Task<List<Dictionary<string, string>>> DuesAsync(
            Guid societyId, ReportFilter filter,
            CancellationToken cancellationToken)
        {
            var invoices = await _database.QueryAsync<DuesRow>(
                @"SELECT i.""Id"" AS ""InvoiceId"", i.""FlatId"",
                         b.""Name"" AS ""BuildingName"", w.""Name"" AS ""WingName"",
                         f.""Identifier"" AS ""FlatIdentifier"", i.""IssueDate"",
                         i.""DueDate"", i.""Total"" AS ""Billed"",
                         COALESCE((SELECT SUM(a.""Amount"")
                                   FROM ""PaymentAllocations"" a
                                   WHERE a.""InvoiceId"" = i.""Id""
                                     AND a.""SocietyId"" = i.""SocietyId""), 0) +
                         COALESCE((SELECT SUM(a.""Amount"")
                                   FROM ""FinancialAdjustmentAllocations"" a
                                   WHERE a.""InvoiceId"" = i.""Id""
                                     AND a.""SocietyId"" = i.""SocietyId""), 0)
                           AS ""Collected"",
                         i.""Status"", c.""StartDate"" AS ""CycleStartDate""
                  FROM ""Invoices"" i
                  JOIN ""Flats"" f ON f.""Id"" = i.""FlatId""
                    AND f.""SocietyId"" = i.""SocietyId""
                  JOIN ""Floors"" fl ON fl.""Id"" = f.""FloorId""
                    AND fl.""SocietyId"" = f.""SocietyId""
                  JOIN ""Wings"" w ON w.""Id"" = fl.""WingId""
                    AND w.""SocietyId"" = f.""SocietyId""
                  JOIN ""Buildings"" b ON b.""Id"" = w.""BuildingId""
                    AND b.""SocietyId"" = f.""SocietyId""
                  JOIN ""BillingCycles"" c ON c.""Id"" = i.""CycleId""
                    AND c.""SocietyId"" = i.""SocietyId""
                  WHERE i.""SocietyId"" = @SocietyId
                    AND i.""Status"" <> 'Cancelled'",
                new { SocietyId = societyId }, cancellationToken);
            var result = new List<Dictionary<string, string>>();
            foreach (var invoice in invoices)
            {
                if (!_workflows.InRange(
                        CivilDate.FromDateTime(invoice.IssueDate), filter))
                    continue;
                var original = Math.Max(0, invoice.Billed - invoice.Collected);
                var penalty = await _penalties.ProjectAsync(
                    societyId, invoice.InvoiceId, _clock.IndiaToday(),
                    cancellationToken);
                var outstanding = original + penalty.Due;
                if (outstanding <= 0)
                    continue;
                result.Add(Row(
                    ("invoiceId", CivilDate.FromDateTime(invoice.CycleStartDate)
                        .ToString("MMMM-yyyy", CultureInfo.InvariantCulture) +
                        " : " + invoice.InvoiceId.ToString("D")),
                    ("buildingName", invoice.BuildingName),
                    ("wingName", invoice.WingName),
                    ("flatIdentifier", invoice.FlatIdentifier),
                    ("issueDate", CivilDate.FromDateTime(invoice.IssueDate).ToString()),
                    ("dueDate", CivilDate.FromDateTime(invoice.DueDate).ToString()),
                    ("billed", Money(invoice.Billed)),
                    ("collected", Money(invoice.Collected)),
                    ("originalOutstanding", Money(original)),
                    ("penaltyDue", Money(penalty.Due)),
                    ("outstanding", Money(outstanding)),
                    ("status", invoice.Status)));
            }
            return result;
        }

        private async Task<List<Dictionary<string, string>>> DefaultersAsync(
            Guid societyId, CancellationToken cancellationToken)
        {
            return await DefaultersFromLedgerAsync(
                societyId,
                await ActiveInvoiceLedgerAsync(
                    societyId, null, cancellationToken),
                _clock.IndiaToday(), cancellationToken);
        }

        private async Task<List<Dictionary<string, string>>> DefaultersFromLedgerAsync(
            Guid societyId, IReadOnlyList<InvoiceLedger> invoices,
            CivilDate today, CancellationToken cancellationToken)
        {
            var groups = invoices
                .Where(item => item.Outstanding > 0 && item.DueDate < today)
                .GroupBy(item => new { item.FlatId, item.FlatIdentifier })
                .Select(group => new DefaulterGroup(
                    group.Key.FlatId, group.Key.FlatIdentifier,
                    group.Sum(item => item.Outstanding),
                    group.Min(item => item.DueDate)))
                .OrderByDescending(item => item.Outstanding)
                .ThenBy(item => item.OldestDue)
                .ThenBy(item => item.FlatIdentifier,
                    StringComparer.OrdinalIgnoreCase)
                .ToList();
            var flatIds = groups.Select(item => item.FlatId).ToList();
            var locations = await FlatLocationsAsync(
                societyId, flatIds, cancellationToken);
            var latest = new Dictionary<Guid, DateTime>();
            foreach (var row in await _database.QueryAsync<LatestPaymentRow>(
                @"SELECT p.""FlatId"", MAX(p.""PaymentDate"") AS ""PaymentDate""
                  FROM ""Payments"" p
                  WHERE p.""SocietyId"" = @SocietyId
                    AND p.""Status"" = 'Recorded'
                  GROUP BY p.""FlatId""",
                new { SocietyId = societyId }, cancellationToken))
                latest[row.FlatId] = row.PaymentDate;
            return groups.Select(item =>
            {
                FlatLocation location;
                locations.TryGetValue(item.FlatId, out location);
                DateTime lastPaid;
                latest.TryGetValue(item.FlatId, out lastPaid);
                return Row(
                    ("buildingName", location == null ? string.Empty : location.BuildingName),
                    ("wingName", location == null ? string.Empty : location.WingName),
                    ("flatIdentifier", item.FlatIdentifier),
                    ("outstanding", Money(item.Outstanding)),
                    ("lastPaidMonthYear", lastPaid == default(DateTime)
                        ? "Never"
                        : lastPaid.ToString(
                            "MMMM yyyy", CultureInfo.InvariantCulture)),
                    ("daysOverdue", (today.DayNumber -
                        item.OldestDue.DayNumber).ToString(
                            CultureInfo.InvariantCulture)));
            }).ToList();
        }

        private async Task<List<InvoiceLedger>> ActiveInvoiceLedgerAsync(
            Guid societyId, IReadOnlyCollection<Guid> flatIds,
            CancellationToken cancellationToken)
        {
            var rows = await _database.QueryAsync<InvoiceLedgerRow>(
                @"SELECT i.""Id"" AS ""InvoiceId"", i.""FlatId"",
                         f.""Identifier"" AS ""FlatIdentifier"", i.""IssueDate"",
                         i.""DueDate"", i.""Total"" AS ""Billed"",
                         COALESCE((SELECT SUM(a.""Amount"")
                                   FROM ""PaymentAllocations"" a
                                   WHERE a.""InvoiceId"" = i.""Id""
                                     AND a.""SocietyId"" = i.""SocietyId""), 0) +
                         COALESCE((SELECT SUM(a.""Amount"")
                                   FROM ""FinancialAdjustmentAllocations"" a
                                   WHERE a.""InvoiceId"" = i.""Id""
                                     AND a.""SocietyId"" = i.""SocietyId""), 0)
                           AS ""Allocated""
                  FROM ""Invoices"" i
                  JOIN ""Flats"" f ON f.""Id"" = i.""FlatId""
                    AND f.""SocietyId"" = i.""SocietyId""
                  WHERE i.""SocietyId"" = @SocietyId
                    AND i.""Status"" <> 'Cancelled'",
                new { SocietyId = societyId }, cancellationToken);
            var scoped = flatIds == null
                ? rows.ToList()
                : rows.Where(item => flatIds.Contains(item.FlatId)).ToList();
            var ledger = new List<InvoiceLedger>(scoped.Count);
            foreach (var row in scoped)
            {
                var original = row.Billed - row.Allocated;
                var penalty = await _penalties.ProjectAsync(
                    societyId, row.InvoiceId, _clock.IndiaToday(),
                    cancellationToken);
                ledger.Add(new InvoiceLedger(
                    row.FlatId, row.FlatIdentifier,
                    CivilDate.FromDateTime(row.IssueDate),
                    CivilDate.FromDateTime(row.DueDate),
                    row.Billed, original, penalty.Due,
                    original + penalty.Due));
            }
            return ledger;
        }

        private async Task<DashboardFinancials> FinancialChartsAsync(
            Guid societyId, CancellationToken cancellationToken)
        {
            var definition = await _database.ExecuteScalarAsync<string>(
                @"SELECT ""FinancialYearDefinition"" FROM ""Societies""
                  WHERE ""Id"" = @SocietyId",
                new { SocietyId = societyId }, cancellationToken);
            var startMonth = _workflows.FinancialYearStartMonth(definition);
            var today = _clock.IndiaToday();
            var currentYear = _workflows.FinancialYearStartYear(
                today, startMonth);
            var firstYear = currentYear - 4;
            var start = new CivilDate(firstYear, startMonth, 1);
            var end = new CivilDate(currentYear + 1, startMonth, 1);
            var invoices = await _database.QueryAsync<FinancialAmountRow>(
                @"SELECT ""DueDate"" AS ""Date"", ""Total"" AS ""Amount""
                  FROM ""Invoices""
                  WHERE ""SocietyId"" = @SocietyId AND ""Status"" <> 'Cancelled'
                    AND ""DueDate"" >= @Start AND ""DueDate"" < @End",
                new { SocietyId = societyId, Start = start, End = end },
                cancellationToken);
            var payments = await _database.QueryAsync<FinancialAmountRow>(
                @"SELECT ""PaymentDate"" AS ""Date"", ""Amount""
                  FROM ""Payments""
                  WHERE ""SocietyId"" = @SocietyId AND ""Status"" = 'Recorded'
                    AND ""PaymentDate"" >= @Start AND ""PaymentDate"" < @End",
                new { SocietyId = societyId, Start = start, End = end },
                cancellationToken);
            var penalties = await _database.QueryAsync<FinancialAmountRow>(
                @"SELECT s.""SettlementDate"" AS ""Date"",
                         s.""Amount"" + s.""TaxAmount"" AS ""Amount""
                  FROM ""PenaltySettlements"" s
                  JOIN ""Payments"" p ON p.""Id"" = s.""PaymentId""
                    AND p.""SocietyId"" = s.""SocietyId""
                  WHERE s.""SocietyId"" = @SocietyId
                    AND s.""ReversedAt"" IS NULL AND p.""Status"" = 'Recorded'
                    AND s.""SettlementDate"" >= @Start
                    AND s.""SettlementDate"" < @End",
                new { SocietyId = societyId, Start = start, End = end },
                cancellationToken);
            var monthly = new List<DashboardMonth>();
            var yearly = new List<DashboardYear>();
            var years = Enumerable.Range(firstYear, 5).ToList();
            foreach (var year in years)
            {
                var yearStart = new CivilDate(year, startMonth, 1);
                decimal invoiceTotal = 0;
                decimal paymentTotal = 0;
                decimal penaltyTotal = 0;
                for (var offset = 0; offset < 12; offset++)
                {
                    var month = yearStart.AddMonths(offset);
                    var invoice = SumForMonth(invoices, month);
                    var payment = SumForMonth(payments, month);
                    var penalty = SumForMonth(penalties, month);
                    monthly.Add(new DashboardMonth(
                        month.ToString("yyyy-MM", CultureInfo.InvariantCulture),
                        invoice, payment, penalty));
                    invoiceTotal += invoice;
                    paymentTotal += payment;
                    penaltyTotal += penalty;
                }
                yearly.Add(new DashboardYear(
                    year, invoiceTotal, paymentTotal, penaltyTotal));
            }
            return new DashboardFinancials(
                startMonth, currentYear, years, monthly, yearly);
        }

        private async Task<AnnualMaintenance> AnnualMaintenanceCollectionAsync(
            Guid societyId, int? requestedYear, CancellationToken cancellationToken)
        {
            var definition = await _database.ExecuteScalarAsync<string>(
                @"SELECT ""FinancialYearDefinition"" FROM ""Societies""
                  WHERE ""Id"" = @SocietyId",
                new { SocietyId = societyId }, cancellationToken);
            var startMonth = _workflows.FinancialYearStartMonth(definition);
            var today = _clock.IndiaToday();
            var currentYear = _workflows.FinancialYearStartYear(
                today, startMonth);
            var firstPayment = await _database.ExecuteScalarAsync<DateTime?>(
                @"SELECT MIN(""PaymentDate"") FROM ""Payments""
                  WHERE ""SocietyId"" = @SocietyId AND ""Status"" = 'Recorded'",
                new { SocietyId = societyId }, cancellationToken);
            var firstYear = firstPayment.HasValue
                ? Math.Min(currentYear, _workflows.FinancialYearStartYear(
                    CivilDate.FromDateTime(firstPayment.Value), startMonth))
                : currentYear;
            var years = Enumerable.Range(
                firstYear, currentYear - firstYear + 1).ToList();
            var selected = requestedYear ?? currentYear;
            if (!years.Contains(selected))
                throw new ReportValidationException(
                    "The selected financial year is not available.");
            var start = new CivilDate(selected, startMonth, 1);
            var end = start.AddYears(1);
            var totals = await _database.QueryAsync<AnnualPaymentRow>(
                @"SELECT ""FlatId"", DATEPART(MONTH, ""PaymentDate"") AS ""Month"",
                         SUM(""Amount"") AS ""Amount""
                  FROM ""Payments""
                  WHERE ""SocietyId"" = @SocietyId AND ""Status"" = 'Recorded'
                    AND ""PaymentDate"" >= @Start AND ""PaymentDate"" < @End
                  GROUP BY ""FlatId"", DATEPART(MONTH, ""PaymentDate"")",
                new { SocietyId = societyId, Start = start, End = end },
                cancellationToken);
            var amountByFlatMonth = totals.ToDictionary(
                item => item.FlatId.ToString("D") + ":" + item.Month,
                item => item.Amount);
            var flats = await _database.QueryAsync<AnnualFlatRow>(
                @"SELECT f.""Id"", f.""Identifier"", b.""Name"" AS ""BuildingName"",
                         w.""Name"" AS ""WingName""
                  FROM ""Flats"" f
                  JOIN ""Floors"" fl ON fl.""Id"" = f.""FloorId""
                    AND fl.""SocietyId"" = f.""SocietyId""
                  JOIN ""Wings"" w ON w.""Id"" = fl.""WingId""
                    AND w.""SocietyId"" = f.""SocietyId""
                  JOIN ""Buildings"" b ON b.""Id"" = w.""BuildingId""
                    AND b.""SocietyId"" = f.""SocietyId""
                  WHERE f.""SocietyId"" = @SocietyId",
                new { SocietyId = societyId }, cancellationToken);
            var owners = await _database.QueryAsync<AnnualOwnerRow>(
                @"SELECT o.""FlatId"", r.""FullName""
                  FROM ""Ownerships"" o
                  JOIN ""Residents"" r ON r.""Id"" = o.""ResidentId""
                    AND r.""SocietyId"" = o.""SocietyId""
                  WHERE o.""SocietyId"" = @SocietyId
                    AND o.""EffectiveFrom"" <= @Today
                    AND (o.""EffectiveUntil"" IS NULL OR o.""EffectiveUntil"" >= @Today)
                    AND r.""Status"" = 'Active'",
                new { SocietyId = societyId, Today = today }, cancellationToken);
            var ownerNames = owners.GroupBy(item => item.FlatId)
                .ToDictionary(
                    group => group.Key,
                    group => string.Join(", ", group.Select(item => item.FullName)
                        .Distinct(StringComparer.Ordinal)
                        .OrderBy(item => item, StringComparer.OrdinalIgnoreCase)));
            var columns = new List<ReportColumn>
            {
                new ReportColumn("buildingName", "Building"),
                new ReportColumn("wingName", "Wing"),
                new ReportColumn("flatIdentifier", "Flat"),
                new ReportColumn("name", "Name")
            };
            for (var offset = 0; offset < 12; offset++)
            {
                var month = start.AddMonths(offset);
                columns.Add(new ReportColumn(
                    MonthColumnKey(month.Month),
                    month.ToString("MMM", CultureInfo.InvariantCulture)
                        .ToUpperInvariant()));
            }
            columns.Add(new ReportColumn("total", "TOTAL"));
            var rows = new List<Dictionary<string, string>>();
            foreach (var flat in flats)
            {
                var fields = new List<(string Key, string Value)>
                {
                    ("buildingName", flat.BuildingName),
                    ("wingName", flat.WingName),
                    ("flatIdentifier", flat.Identifier),
                    ("name", ownerNames.ContainsKey(flat.Id)
                        ? ownerNames[flat.Id] : string.Empty)
                };
                decimal total = 0;
                for (var offset = 0; offset < 12; offset++)
                {
                    var month = start.AddMonths(offset);
                    var key = flat.Id.ToString("D") + ":" + month.Month;
                    decimal amount;
                    amountByFlatMonth.TryGetValue(key, out amount);
                    total += amount;
                    fields.Add((MonthColumnKey(month.Month),
                        amount == 0 ? string.Empty : Money(amount)));
                }
                fields.Add(("total", Money(total)));
                rows.Add(Row(fields.ToArray()));
            }
            var worksheets = rows.GroupBy(row => new
            {
                BuildingName = row["buildingName"],
                WingName = row["wingName"]
            })
            .OrderBy(group => group.Key.BuildingName,
                StringComparer.OrdinalIgnoreCase)
            .ThenBy(group => group.Key.WingName,
                StringComparer.OrdinalIgnoreCase)
            .Select(group =>
            {
                var sheetRows = _workflows.SortRows(
                    group.ToList(), "flatIdentifier", "asc");
                var fields = new List<(string Key, string Value)>
                {
                    ("buildingName", group.Key.BuildingName),
                    ("wingName", group.Key.WingName),
                    ("flatIdentifier", string.Empty),
                    ("name", "TOTAL")
                };
                decimal overall = 0;
                foreach (var column in columns.Where(item =>
                    item.Key.StartsWith("month", StringComparison.Ordinal)))
                {
                    var amount = sheetRows.Sum(row =>
                        string.IsNullOrEmpty(row[column.Key])
                            ? 0
                            : decimal.Parse(
                                row[column.Key], NumberStyles.Number,
                                CultureInfo.InvariantCulture));
                    fields.Add((column.Key, Money(amount)));
                    overall += amount;
                }
                fields.Add(("total", Money(overall)));
                sheetRows.Add(Row(fields.ToArray()));
                return new ReportWorksheet(
                    group.Key.BuildingName + " - " + group.Key.WingName,
                    sheetRows);
            }).ToList();
            if (worksheets.Count == 0)
                worksheets.Add(new ReportWorksheet(
                    "Annual Summary",
                    new List<Dictionary<string, string>>()));
            return new AnnualMaintenance(
                rows, columns,
                new ReportFinancialYears(
                    startMonth, currentYear, selected, years),
                worksheets);
        }

        private async Task<Dictionary<Guid, FlatLocation>> FlatLocationsAsync(
            Guid societyId, IReadOnlyCollection<Guid> flatIds,
            CancellationToken cancellationToken)
        {
            if (flatIds == null || flatIds.Count == 0)
                return new Dictionary<Guid, FlatLocation>();
            var rows = await _database.QueryAsync<FlatLocationRow>(
                @"SELECT f.""Id"", b.""Name"" AS ""BuildingName"",
                         w.""Name"" AS ""WingName""
                  FROM ""Flats"" f
                  JOIN ""Floors"" fl ON fl.""Id"" = f.""FloorId""
                    AND fl.""SocietyId"" = f.""SocietyId""
                  JOIN ""Wings"" w ON w.""Id"" = fl.""WingId""
                    AND w.""SocietyId"" = f.""SocietyId""
                  JOIN ""Buildings"" b ON b.""Id"" = w.""BuildingId""
                    AND b.""SocietyId"" = f.""SocietyId""
                  WHERE f.""SocietyId"" = @SocietyId",
                new { SocietyId = societyId }, cancellationToken);
            return rows.Where(item => flatIds.Contains(item.Id))
                .ToDictionary(
                    item => item.Id,
                    item => new FlatLocation(
                        item.BuildingName, item.WingName));
        }

        private static decimal SumForMonth(
            IEnumerable<FinancialAmountRow> values, CivilDate month)
        {
            return values.Where(item =>
                    CivilDate.FromDateTime(item.Date).Year == month.Year &&
                    CivilDate.FromDateTime(item.Date).Month == month.Month)
                .Sum(item => item.Amount);
        }

        private static string MonthColumnKey(int month)
        {
            return "month" + month.ToString("D2", CultureInfo.InvariantCulture);
        }

        private static DashboardCard Number(
            string key, string label, int value)
        {
            return new DashboardCard(
                key, label, value.ToString(CultureInfo.InvariantCulture),
                "number");
        }

        private static DashboardCard Currency(
            string key, string label, decimal value)
        {
            return new DashboardCard(key, label, Money(value), "currency");
        }

        private static Dictionary<string, string> Row(
            params (string Key, string Value)[] values)
        {
            return values.ToDictionary(
                item => item.Key, item => item.Value ?? string.Empty,
                StringComparer.Ordinal);
        }

        private static string Money(decimal amount)
        {
            return amount.ToString("0.00", CultureInfo.InvariantCulture);
        }

        private class CollectionRow
        {
            public string BuildingName { get; set; }
            public string WingName { get; set; }
            public string FlatIdentifier { get; set; }
            public DateTime PaymentDate { get; set; }
            public decimal Amount { get; set; }
            public string Mode { get; set; }
            public string Status { get; set; }
        }

        private sealed class PaymentHistoryRow : CollectionRow
        {
            public string PaymentId { get; set; }
            public string PayerReference { get; set; }
            public string ExternalReference { get; set; }
        }

        private sealed class OccupancyRow
        {
            public string BuildingName { get; set; }
            public string WingName { get; set; }
            public string FlatIdentifier { get; set; }
            public string Type { get; set; }
            public decimal Area { get; set; }
            public string OccupancyStatus { get; set; }
            public int Occupants { get; set; }
        }

        private sealed class DuesRow
        {
            public Guid InvoiceId { get; set; }
            public Guid FlatId { get; set; }
            public string BuildingName { get; set; }
            public string WingName { get; set; }
            public string FlatIdentifier { get; set; }
            public DateTime IssueDate { get; set; }
            public DateTime DueDate { get; set; }
            public DateTime CycleStartDate { get; set; }
            public decimal Billed { get; set; }
            public decimal Collected { get; set; }
            public string Status { get; set; }
        }

        private sealed class FlatSummaryRow
        {
            public Guid Id { get; set; }
            public string OccupancyStatus { get; set; }
        }

        private sealed class OwnershipScopeRow
        {
            public Guid FlatId { get; set; }
            public DateTime EffectiveFrom { get; set; }
            public DateTime? EffectiveUntil { get; set; }
        }

        private sealed class OwnerPaymentRow
        {
            public Guid Id { get; set; }
            public Guid FlatId { get; set; }
            public string FlatIdentifier { get; set; }
            public DateTime PaymentDate { get; set; }
            public decimal Amount { get; set; }
            public string Status { get; set; }
            public DateTimeOffset CreatedAt { get; set; }
        }

        private sealed class InvoiceLedgerRow
        {
            public Guid InvoiceId { get; set; }
            public Guid FlatId { get; set; }
            public string FlatIdentifier { get; set; }
            public DateTime IssueDate { get; set; }
            public DateTime DueDate { get; set; }
            public decimal Billed { get; set; }
            public decimal Allocated { get; set; }
        }

        private sealed class FinancialAmountRow
        {
            public DateTime Date { get; set; }
            public decimal Amount { get; set; }
        }

        private sealed class AnnualPaymentRow
        {
            public Guid FlatId { get; set; }
            public int Month { get; set; }
            public decimal Amount { get; set; }
        }

        private sealed class AnnualFlatRow
        {
            public Guid Id { get; set; }
            public string Identifier { get; set; }
            public string BuildingName { get; set; }
            public string WingName { get; set; }
        }

        private sealed class AnnualOwnerRow
        {
            public Guid FlatId { get; set; }
            public string FullName { get; set; }
        }

        private sealed class FlatLocationRow
        {
            public Guid Id { get; set; }
            public string BuildingName { get; set; }
            public string WingName { get; set; }
        }

        private sealed class LatestPaymentRow
        {
            public Guid FlatId { get; set; }
            public DateTime PaymentDate { get; set; }
        }

        private sealed class InvoiceLedger
        {
            public InvoiceLedger(
                Guid flatId, string flatIdentifier, CivilDate issueDate,
                CivilDate dueDate, decimal billed, decimal originalOutstanding,
                decimal penaltyDue, decimal outstanding)
            {
                FlatId = flatId;
                FlatIdentifier = flatIdentifier;
                IssueDate = issueDate;
                DueDate = dueDate;
                Billed = billed;
                OriginalOutstanding = originalOutstanding;
                PenaltyDue = penaltyDue;
                Outstanding = outstanding;
            }

            public Guid FlatId { get; private set; }
            public string FlatIdentifier { get; private set; }
            public CivilDate IssueDate { get; private set; }
            public CivilDate DueDate { get; private set; }
            public decimal Billed { get; private set; }
            public decimal OriginalOutstanding { get; private set; }
            public decimal PenaltyDue { get; private set; }
            public decimal Outstanding { get; private set; }
        }

        private sealed class DefaulterGroup
        {
            public DefaulterGroup(
                Guid flatId, string flatIdentifier, decimal outstanding,
                CivilDate oldestDue)
            {
                FlatId = flatId;
                FlatIdentifier = flatIdentifier;
                Outstanding = outstanding;
                OldestDue = oldestDue;
            }

            public Guid FlatId { get; private set; }
            public string FlatIdentifier { get; private set; }
            public decimal Outstanding { get; private set; }
            public CivilDate OldestDue { get; private set; }
        }

        private sealed class FlatLocation
        {
            public FlatLocation(string buildingName, string wingName)
            {
                BuildingName = buildingName;
                WingName = wingName;
            }

            public string BuildingName { get; private set; }
            public string WingName { get; private set; }
        }

        private sealed class AnnualMaintenance
        {
            public AnnualMaintenance(
                List<Dictionary<string, string>> rows,
                IReadOnlyList<ReportColumn> columns,
                ReportFinancialYears financialYears,
                IReadOnlyList<ReportWorksheet> worksheets)
            {
                Rows = rows;
                Columns = columns;
                FinancialYears = financialYears;
                Worksheets = worksheets;
            }

            public List<Dictionary<string, string>> Rows { get; private set; }
            public IReadOnlyList<ReportColumn> Columns { get; private set; }
            public ReportFinancialYears FinancialYears { get; private set; }
            public IReadOnlyList<ReportWorksheet> Worksheets { get; private set; }
        }
    }
}
