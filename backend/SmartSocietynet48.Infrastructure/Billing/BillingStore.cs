using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using QRCoder;
using SmartSociety.Application.Billing;
using SmartSociety.Application.Finance;
using SmartSociety.Application.Infrastructure;
using SmartSociety.Application.Payments;
using SmartSociety.Application.Stores;
using SmartSociety.Domain.Auditing;
using SmartSociety.Domain.Billing;
using SmartSociety.Domain.Payments;
using SmartSociety.Domain.Societies;
using SmartSocietynet48.Infrastructure.Documents;
using SmartSocietynet48.Infrastructure.Persistence;

namespace SmartSocietynet48.Infrastructure.Billing
{
    public sealed class BillingStore :
        IBillingStore, IInvoiceService, IPenaltyCalculator,
        IInvoicePaymentRequestService
    {
        private readonly DatabaseScope _database;
        private readonly SmartSociety.Application.Auditing.IAuditWriter _audit;
        private readonly IClock _clock;
        private readonly BillingWorkflows _workflows;
        private readonly string _recipientVpa;
        private IAdvanceAllocator? _advanceAllocator;

        public BillingStore(
            DatabaseScope database,
            SmartSociety.Application.Auditing.IAuditWriter audit,
            IClock clock,
            BillingWorkflows workflows,
            string recipientVpa)
        {
            _database = database ?? throw new ArgumentNullException(nameof(database));
            _audit = audit ?? throw new ArgumentNullException(nameof(audit));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _workflows = workflows ?? throw new ArgumentNullException(nameof(workflows));
            _recipientVpa = recipientVpa;
        }

        public void SetAdvanceAllocator(IAdvanceAllocator advanceAllocator)
        {
            _advanceAllocator = advanceAllocator ?? throw new ArgumentNullException(nameof(advanceAllocator));
        }

        public async Task<IReadOnlyList<ChargeRule>> ListChargeRulesAsync(
            Guid societyId, CancellationToken cancellationToken)
        {
            var rows = await _database.QueryAsync<ChargeRuleRow>(
                @"SELECT ""Id"", ""SocietyId"", ""FlatId"", ""Name"", ""Category"", ""Basis"",
                         ""Rate"", ""TaxRate"", ""InvoiceGroup"", ""Applicability"",
                         ""QuantitySource"", ""EffectiveFrom"", ""EffectiveUntil"", ""Version"",
                         ""CreatedAt"", LOWER(CONVERT(nvarchar(36), ""CreatedBy"")) AS ""CreatedBy""
                  FROM ""ChargeRules"" WHERE ""SocietyId"" = @SocietyId",
                new { SocietyId = societyId }, cancellationToken);
            return rows.Select(ToChargeRule).ToList();
        }

        public async Task<IReadOnlyList<BillingCycle>> ListBillingCyclesAsync(
            Guid societyId, CancellationToken cancellationToken)
        {
            var rows = await _database.QueryAsync<BillingCycleRow>(
                @"SELECT ""Id"", ""SocietyId"", ""Name"", ""StartDate"", ""EndDate"",
                         ""DueDate"", ""CreatedAt"", LOWER(CONVERT(nvarchar(36), ""CreatedBy"")) AS ""CreatedBy""
                  FROM ""BillingCycles"" WHERE ""SocietyId"" = @SocietyId",
                new { SocietyId = societyId }, cancellationToken);
            return rows.Select(ToCycle).ToList();
        }

        public Task<Invoice> FindInvoiceAsync(
            Guid societyId, Guid invoiceId, CancellationToken cancellationToken)
        {
            return LoadInvoiceAsync(societyId, invoiceId, cancellationToken);
        }

        public Task<IReadOnlyList<InvoicePaymentRequest>> ListInvoiceRequestsAsync(
            Guid invoiceId, CancellationToken cancellationToken)
        {
            return LoadInvoicePaymentRequestsAsync(
                Guid.Empty, invoiceId, cancellationToken);
        }

        public Task AddChargeRuleAsync(
            ChargeRule chargeRule, CancellationToken cancellationToken)
        {
            return ExecuteAsync(
                @"INSERT INTO ""ChargeRules""
                  (""Id"", ""SocietyId"", ""FlatId"", ""Name"", ""Category"", ""Basis"",
                   ""Rate"", ""TaxRate"", ""InvoiceGroup"", ""Applicability"",
                   ""QuantitySource"", ""EffectiveFrom"", ""EffectiveUntil"", ""Version"",
                   ""CreatedAt"", ""CreatedBy"")
                  VALUES (@Id, @SocietyId, @FlatId, @Name, @Category, @Basis, @Rate,
                          @TaxRate, @InvoiceGroup, @Applicability, @QuantitySource,
                          @EffectiveFrom, @EffectiveUntil, @Version, @CreatedAt, @CreatedBy)",
                new
                {
                    chargeRule.Id,
                    chargeRule.SocietyId,
                    chargeRule.FlatId,
                    chargeRule.Name,
                    chargeRule.Category,
                    Basis = chargeRule.Basis.ToString(),
                    chargeRule.Rate,
                    chargeRule.TaxRate,
                    chargeRule.InvoiceGroup,
                    Applicability = chargeRule.Applicability.ToString(),
                    QuantitySource = chargeRule.QuantitySource.ToString(),
                    chargeRule.EffectiveFrom,
                    chargeRule.EffectiveUntil,
                    chargeRule.Version,
                    chargeRule.CreatedAt,
                    CreatedBy = Guid.Parse(chargeRule.CreatedBy)
                }, cancellationToken);
        }

        public Task AddBillingCycleAsync(
            BillingCycle cycle, CancellationToken cancellationToken)
        {
            return ExecuteAsync(
                @"INSERT INTO ""BillingCycles""
                  (""Id"", ""SocietyId"", ""Name"", ""StartDate"", ""EndDate"",
                   ""DueDate"", ""CreatedAt"", ""CreatedBy"")
                  VALUES (@Id, @SocietyId, @Name, @StartDate, @EndDate, @DueDate,
                          @CreatedAt, @CreatedBy)",
                new
                {
                    cycle.Id,
                    cycle.SocietyId,
                    cycle.Name,
                    cycle.StartDate,
                    cycle.EndDate,
                    cycle.DueDate,
                    cycle.CreatedAt,
                    CreatedBy = Guid.Parse(cycle.CreatedBy)
                }, cancellationToken);
        }

        public async Task AddInvoiceAsync(
            Invoice invoice, IReadOnlyList<InvoiceLine> lines,
            CancellationToken cancellationToken)
        {
            await ExecuteAsync(
                @"INSERT INTO ""Invoices""
                  (""Id"", ""SocietyId"", ""FlatId"", ""CycleId"", ""InvoiceGroup"",
                   ""IssueDate"", ""DueDate"", ""Status"", ""Subtotal"", ""TaxTotal"",
                   ""Total"", ""Currency"", ""CreatedAt"", ""CreatedBy"",
                   ""RecipientType"", ""RecipientName"", ""RecipientPersonProfileId"",
                   ""RecipientAssignmentId"", ""RecipientResolvedAt"")
                  VALUES (@Id, @SocietyId, @FlatId, @CycleId, @InvoiceGroup,
                          @IssueDate, @DueDate, @Status, @Subtotal, @TaxTotal,
                          @Total, @Currency, @CreatedAt, @CreatedBy, @RecipientType,
                          @RecipientName, @RecipientPersonProfileId,
                          @RecipientAssignmentId, @RecipientResolvedAt)",
                new
                {
                    invoice.Id,
                    invoice.SocietyId,
                    invoice.FlatId,
                    invoice.CycleId,
                    invoice.InvoiceGroup,
                    invoice.IssueDate,
                    invoice.DueDate,
                    Status = invoice.Status.ToString(),
                    invoice.Subtotal,
                    invoice.TaxTotal,
                    invoice.Total,
                    invoice.Currency,
                    invoice.CreatedAt,
                    CreatedBy = Guid.Parse(invoice.CreatedBy),
                    RecipientType = invoice.RecipientType.ToString(),
                    invoice.RecipientName,
                    invoice.RecipientPersonProfileId,
                    invoice.RecipientAssignmentId,
                    invoice.RecipientResolvedAt
                }, cancellationToken);
            foreach (var line in lines)
                await ExecuteAsync(
                    @"INSERT INTO ""InvoiceLines""
                      (""Id"", ""SocietyId"", ""InvoiceId"", ""RuleId"", ""Category"",
                       ""LineCategory"", ""RuleName"", ""RuleVersion"", ""Basis"", ""Quantity"",
                       ""UnitRate"", ""Amount"", ""TaxRate"", ""TaxAmount"", ""CreatedAt"")
                      VALUES (@Id, @SocietyId, @InvoiceId, @RuleId, @Category,
                              @LineCategory, @RuleName, @RuleVersion, @Basis, @Quantity,
                              @UnitRate, @Amount, @TaxRate, @TaxAmount, @CreatedAt)",
                    new
                    {
                        line.Id,
                        line.SocietyId,
                        line.InvoiceId,
                        line.RuleId,
                        line.Category,
                        LineCategory = line.LineCategory.ToString(),
                        line.RuleName,
                        line.RuleVersion,
                        Basis = line.Basis.ToString(),
                        line.Quantity,
                        line.UnitRate,
                        line.Amount,
                        line.TaxRate,
                        line.TaxAmount,
                        line.CreatedAt
                    }, cancellationToken);
        }

        public async Task<CollectionPage<ChargeRuleRecord>> ListChargeRulesAsync(
            Guid societyId, int page, int pageSize, CancellationToken cancellationToken)
        {
            _workflows.ValidatePage(page, pageSize);
            var offset = _workflows.CheckedOffset(page, pageSize);
            var rows = await _database.QueryAsync<ChargeRuleRow>(
                @"SELECT ""Id"", ""SocietyId"", ""FlatId"", ""Name"", ""Category"", ""Basis"",
                         ""Rate"", ""TaxRate"", ""InvoiceGroup"", ""Applicability"",
                         ""QuantitySource"", ""EffectiveFrom"", ""EffectiveUntil"", ""Version"",
                         ""CreatedAt"", LOWER(CONVERT(nvarchar(36), ""CreatedBy"")) AS ""CreatedBy""
                  FROM ""ChargeRules"" WHERE ""SocietyId"" = @SocietyId
                  ORDER BY ""Category"", ""Name"", ""Id""
                  OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY",
                new
                {
                    SocietyId = societyId,
                    Offset = offset,
                    PageSize = pageSize
                }, cancellationToken);
            var total = await _database.ExecuteScalarAsync<int>(
                @"SELECT COUNT(*) FROM ""ChargeRules"" WHERE ""SocietyId"" = @SocietyId",
                new { SocietyId = societyId }, cancellationToken);
            return new CollectionPage<ChargeRuleRecord>(
                rows.Select(ToRecord).ToList(), page, pageSize, total);
        }

        public async Task<ChargeRuleRecord> CreateChargeRuleAsync(
            string actorId, string traceId, Guid societyId, CreateChargeRule request,
            CancellationToken cancellationToken)
        {
            var validated = _workflows.ValidateChargeRule(request);
            request = validated.Input;
            await _database.BeginAsync(cancellationToken);
            try
            {
                await _database.AcquireFinancialLockAsync(
                    FinancialLockResource.ChargeRules(societyId), cancellationToken);
                if (request.FlatId.HasValue && await _database.ExecuteScalarAsync<int>(
                        @"SELECT COUNT(*) FROM ""Flats""
                      WHERE ""SocietyId"" = @SocietyId AND ""Id"" = @FlatId",
                        new { SocietyId = societyId, request.FlatId },
                        cancellationToken) == 0)
                    throw new BillingValidationException(
                        "The flat does not belong to this society.");
                var end = request.EffectiveUntil ?? CivilDate.MaxValue;
                if (await _database.ExecuteScalarAsync<int>(
                        @"SELECT COUNT(*) FROM ""ChargeRules""
                      WHERE ""SocietyId"" = @SocietyId AND ""Category"" = @Category
                        AND DATALENGTH(""Category"") = DATALENGTH(@Category)
                        AND ((""FlatId"" IS NULL AND @FlatId IS NULL) OR ""FlatId"" = @FlatId)
                        AND ""EffectiveFrom"" <= @End
                        AND (""EffectiveUntil"" IS NULL OR ""EffectiveUntil"" >= @Start)",
                        new
                        {
                            SocietyId = societyId,
                            request.Category,
                            request.FlatId,
                            Start = request.EffectiveFrom,
                            End = end
                        }, cancellationToken) != 0)
                    throw new BillingValidationException(
                        "An overlapping effective rule exists for this category.");
                var rule = new ChargeRule
                {
                    Id = Guid.NewGuid(),
                    SocietyId = societyId,
                    FlatId = request.FlatId,
                    Name = request.Name,
                    Category = request.Category,
                    Basis = validated.Basis,
                    Rate = request.Rate,
                    TaxRate = request.TaxRate,
                    EffectiveFrom = request.EffectiveFrom,
                    EffectiveUntil = request.EffectiveUntil,
                    Version = 1,
                    InvoiceGroup = request.InvoiceGroup,
                    Applicability = validated.Applicability,
                    QuantitySource = validated.QuantitySource,
                    CreatedAt = _clock.UtcNow,
                    CreatedBy = actorId
                };
                await AddChargeRuleAsync(rule, cancellationToken);
                StageAudit(actorId, traceId, "Create", "ChargeRule",
                    societyId, rule.Id);
                await _database.CommitAsync(cancellationToken);
                return ToRecord(rule);
            }
            catch
            {
                await _database.RollbackAsync(CancellationToken.None);
                throw;
            }
        }

        public async Task<CollectionPage<BillingCycleRecord>> ListBillingCyclesAsync(
            Guid societyId, int page, int pageSize, CancellationToken cancellationToken)
        {
            _workflows.ValidatePage(page, pageSize);
            var offset = _workflows.CheckedOffset(page, pageSize);
            var rows = await _database.QueryAsync<BillingCycleRow>(
                @"SELECT ""Id"", ""SocietyId"", ""Name"", ""StartDate"", ""EndDate"",
                         ""DueDate"", ""CreatedAt"", LOWER(CONVERT(nvarchar(36), ""CreatedBy"")) AS ""CreatedBy""
                  FROM ""BillingCycles"" WHERE ""SocietyId"" = @SocietyId
                  ORDER BY ""StartDate"" DESC, ""Id""
                  OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY",
                new { SocietyId = societyId, Offset = offset, PageSize = pageSize },
                cancellationToken);
            var total = await _database.ExecuteScalarAsync<int>(
                @"SELECT COUNT(*) FROM ""BillingCycles"" WHERE ""SocietyId"" = @SocietyId",
                new { SocietyId = societyId }, cancellationToken);
            return new CollectionPage<BillingCycleRecord>(
                rows.Select(item => new BillingCycleRecord(
                    item.Id, item.Name, CivilDate.FromDateTime(item.StartDate),
                    CivilDate.FromDateTime(item.EndDate),
                    CivilDate.FromDateTime(item.DueDate))).ToList(),
                page, pageSize, total);
        }

        public async Task<BillingCycleRecord> CreateBillingCycleAsync(
            string actorId, string traceId, Guid societyId,
            CreateBillingCycle request, CancellationToken cancellationToken)
        {
            request = _workflows.ValidateBillingCycle(request);
            await _database.BeginAsync(cancellationToken);
            try
            {
                await _database.AcquireFinancialLockAsync(
                    FinancialLockResource.BillingCycles(societyId), cancellationToken);
                if (await _database.ExecuteScalarAsync<int>(
                        @"SELECT COUNT(*) FROM ""BillingCycles""
                      WHERE ""SocietyId"" = @SocietyId
                        AND ((""Name"" = @Name AND DATALENGTH(""Name"") = DATALENGTH(@Name)) OR
                             (""StartDate"" <= @EndDate AND ""EndDate"" >= @StartDate))",
                        new
                        {
                            SocietyId = societyId,
                            Name = request.Name,
                            StartDate = request.StartDate,
                            EndDate = request.EndDate
                        }, cancellationToken) != 0)
                    throw new BillingValidationException(
                        "The billing cycle name or period is already in use.");
                var cycle = new BillingCycle
                {
                    Id = Guid.NewGuid(),
                    SocietyId = societyId,
                    Name = request.Name,
                    StartDate = request.StartDate,
                    EndDate = request.EndDate,
                    DueDate = request.DueDate,
                    CreatedAt = _clock.UtcNow,
                    CreatedBy = actorId
                };
                await AddBillingCycleAsync(cycle, cancellationToken);
                StageAudit(actorId, traceId, "Create", "BillingCycle",
                    societyId, cycle.Id);
                await _database.CommitAsync(cancellationToken);
                return new BillingCycleRecord(
                    cycle.Id, cycle.Name, cycle.StartDate, cycle.EndDate, cycle.DueDate);
            }
            catch
            {
                await _database.RollbackAsync(CancellationToken.None);
                throw;
            }
        }

        public async Task<InvoiceDetail> GetInvoiceAsync(
            Guid societyId, Guid invoiceId, CancellationToken cancellationToken)
        {
            var invoice = await LoadInvoiceAsync(
                societyId, invoiceId, cancellationToken);
            if (invoice == null)
                return null;
            var context = await _database.QuerySingleAsync<InvoiceContextRow>(
                @"SELECT f.""Identifier"" AS ""FlatIdentifier"", c.""Name"" AS ""CycleName"",
                         c.""StartDate"", c.""EndDate"", s.""Name"" AS ""SocietyName"",
                         s.""Address"" AS ""SocietyAddress""
                  FROM ""Invoices"" i
                  JOIN ""Flats"" f ON f.""Id"" = i.""FlatId"" AND f.""SocietyId"" = i.""SocietyId""
                  JOIN ""BillingCycles"" c ON c.""Id"" = i.""CycleId"" AND c.""SocietyId"" = i.""SocietyId""
                  JOIN ""Societies"" s ON s.""Id"" = i.""SocietyId""
                  WHERE i.""Id"" = @InvoiceId AND i.""SocietyId"" = @SocietyId",
                new { InvoiceId = invoiceId, SocietyId = societyId },
                cancellationToken);
            var lines = await _database.QueryAsync<InvoiceLineRow>(
                @"SELECT ""Id"", ""Category"", ""LineCategory"", ""RuleName"", ""RuleVersion"",
                         ""Basis"", ""Quantity"", ""UnitRate"", ""Amount"", ""TaxRate"", ""TaxAmount""
                  FROM ""InvoiceLines"" WHERE ""InvoiceId"" = @InvoiceId
                    AND ""SocietyId"" = @SocietyId
                  ORDER BY ""Category"", ""Id""",
                new { InvoiceId = invoiceId, SocietyId = societyId },
                cancellationToken);
            var owners = new List<string> { invoice.RecipientName };
            var penalty = await ProjectAsync(
                societyId, invoiceId, _clock.IndiaToday(), cancellationToken);
            var originalOutstanding = await OriginalOutstandingAsync(
                societyId, invoiceId, cancellationToken);
            var status = _workflows.DisplayStatus(
                invoice.Status, originalOutstanding, penalty.Due);
            return new InvoiceDetail(
                invoice.Id, invoice.FlatId, context.FlatIdentifier, owners,
                context.SocietyName, context.SocietyAddress, invoice.CycleId,
                context.CycleName, CivilDate.FromDateTime(context.StartDate),
                CivilDate.FromDateTime(context.EndDate), invoice.IssueDate,
                invoice.DueDate, status, invoice.Subtotal, invoice.TaxTotal,
                invoice.Total, originalOutstanding, penalty.Due,
                originalOutstanding + penalty.Due, invoice.Currency,
                AmountInWords(originalOutstanding + penalty.Due),
                invoice.InvoiceGroup, penalty,
                lines.Select(row => new InvoiceLineRecord(
                    row.Id, row.Category, row.LineCategory, row.RuleName,
                    row.RuleVersion, row.Basis, row.Quantity, row.UnitRate,
                    row.Amount, row.TaxRate, row.TaxAmount)).ToList());
        }

        public async Task<CollectionPage<InvoiceSummary>> ListInvoicesAsync(
            string userId, IReadOnlyList<string> roles, Guid societyId,
            InvoiceListFilter filter, CancellationToken cancellationToken)
        {
            _workflows.ValidateFilter(filter);
            var privileged = _workflows.IsPrivileged(roles);
            var parameters = new Dapper.DynamicParameters();
            parameters.Add("SocietyId", societyId);
            parameters.Add("Offset", _workflows.CheckedOffset(filter.Page, filter.PageSize));
            parameters.Add("PageSize", filter.PageSize);
            var conditions = new List<string>
            {
                @"i.""SocietyId"" = @SocietyId"
            };
            if (filter.CycleId.HasValue)
            {
                conditions.Add(@"i.""CycleId"" = @CycleId");
                parameters.Add("CycleId", filter.CycleId);
            }
            if (filter.FlatId.HasValue)
            {
                conditions.Add(@"i.""FlatId"" = @FlatId");
                parameters.Add("FlatId", filter.FlatId);
            }
            if (!string.IsNullOrWhiteSpace(filter.InvoiceGroup))
            {
                conditions.Add(@"i.""InvoiceGroup"" = @InvoiceGroup AND DATALENGTH(i.""InvoiceGroup"") = DATALENGTH(@InvoiceGroup)");
                parameters.Add("InvoiceGroup", filter.InvoiceGroup);
            }
            if (!string.IsNullOrWhiteSpace(filter.Status))
            {
                conditions.Add(@"i.""Status"" = @Status");
                parameters.Add("Status", _workflows.ParseInvoiceStatus(filter.Status).ToString());
            }
            if (filter.IssueMonth.HasValue || filter.IssueYear.HasValue)
            {
                var period = _workflows.InvoiceIssuePeriod(filter);
                conditions.Add(@"i.""IssueDate"" >= @PeriodStart");
                conditions.Add(@"i.""IssueDate"" < @PeriodEnd");
                parameters.Add("PeriodStart", period.Start);
                parameters.Add("PeriodEnd", period.EndExclusive);
            }
            else
            {
                conditions.Add(@"i.""IssueDate"" >= @FromDate");
                parameters.Add("FromDate", filter.FromDate);
            }
            if (!privileged)
            {
                conditions.Add(
                    @"EXISTS (
                      SELECT 1 FROM ""Ownerships"" o
                      JOIN ""Residents"" r ON r.""Id"" = o.""ResidentId""
                        AND r.""SocietyId"" = o.""SocietyId""
                      WHERE o.""SocietyId"" = i.""SocietyId""
                        AND o.""FlatId"" = i.""FlatId""
                        AND r.""UserId"" = @UserId
                        AND r.""Status"" = 'Active'
                        AND o.""EffectiveFrom"" <= i.""IssueDate""
                        AND (o.""EffectiveUntil"" IS NULL OR o.""EffectiveUntil"" >= i.""IssueDate""))");
                parameters.Add("UserId", Guid.Parse(userId));
            }
            var where = string.Join(" AND ", conditions);
            var rows = await _database.QueryAsync<InvoiceSummaryRow>(
                @"SELECT i.""Id"", i.""FlatId"", f.""Identifier"" AS ""FlatIdentifier"",
                         i.""CycleId"", c.""Name"" AS ""CycleName"", i.""IssueDate"",
                         i.""DueDate"", i.""Status"", i.""Total"", i.""Currency"",
                         i.""InvoiceGroup""
                  FROM ""Invoices"" i
                  JOIN ""Flats"" f ON f.""Id"" = i.""FlatId"" AND f.""SocietyId"" = i.""SocietyId""
                  JOIN ""BillingCycles"" c ON c.""Id"" = i.""CycleId"" AND c.""SocietyId"" = i.""SocietyId""
                  WHERE " + where + @"
                  ORDER BY i.""IssueDate"" DESC, f.""Identifier"", i.""Id""
                  OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY",
                parameters, cancellationToken);
            var items = new List<InvoiceSummary>();
            foreach (var row in rows)
            {
                var penalty = await ProjectAsync(
                    societyId, row.Id, _clock.IndiaToday(), cancellationToken);
                var outstanding = await OriginalOutstandingAsync(
                    societyId, row.Id, cancellationToken);
                items.Add(new InvoiceSummary(
                    row.Id, row.FlatId, row.FlatIdentifier, row.CycleId,
                    row.CycleName, CivilDate.FromDateTime(row.IssueDate),
                    CivilDate.FromDateTime(row.DueDate),
                    _workflows.DisplayStatus(
                        (InvoiceStatus)Enum.Parse(typeof(InvoiceStatus), row.Status),
                        outstanding, penalty.Due),
                    row.Total, outstanding, penalty.Due, outstanding + penalty.Due,
                    row.Currency, row.InvoiceGroup, penalty));
            }
            var total = await _database.ExecuteScalarAsync<int>(
                @"SELECT COUNT(*) FROM ""Invoices"" i WHERE " + where,
                parameters, cancellationToken);
            return new CollectionPage<InvoiceSummary>(
                items, filter.Page, filter.PageSize, total);
        }

        public async Task<byte[]> GetInvoicePdfAsync(
            Guid societyId, Guid invoiceId, CancellationToken cancellationToken)
        {
            var invoice = await GetInvoiceAsync(
                societyId, invoiceId, cancellationToken);
            if (invoice == null)
                return null;
            var paymentRequest = await EnsureCurrentAsync(
                societyId, invoice, cancellationToken);
            return InvoicePdfSerializer.Serialize(invoice, paymentRequest.Request);
        }

        public async Task<InvoiceGenerationResult> GenerateAsync(
            string actorId, string traceId, Guid societyId, Guid cycleId,
            string invoiceGroup, IReadOnlyList<Guid> flatIds,
            CancellationToken cancellationToken)
        {
            invoiceGroup = _workflows.ValidateGeneration(invoiceGroup, flatIds);
            if (_advanceAllocator == null)
                throw new InvalidOperationException("The advance allocator has not been configured.");
            var cycle = await LoadCycleAsync(societyId, cycleId, cancellationToken);
            if (cycle == null)
                throw new BillingValidationException(
                    "The billing cycle does not belong to this society.");
            var rules = (await ListChargeRulesAsync(
                    societyId, cancellationToken))
                .Where(item =>
                    item.InvoiceGroup == invoiceGroup &&
                    item.EffectiveFrom <= cycle.StartDate &&
                    (!item.EffectiveUntil.HasValue || item.EffectiveUntil.Value >= cycle.EndDate))
                .ToList();
            var items = new List<InvoiceGenerationItem>();
            var created = 0;
            foreach (var flatId in flatIds.Distinct().OrderBy(id => id))
            {
                await _database.AcquireFinancialLockAsync(
                    FinancialLockResource.Flat(flatId), cancellationToken);
                var existing = await _database.ExecuteScalarAsync<int>(
                    @"SELECT COUNT(*) FROM ""Invoices""
                      WHERE ""SocietyId"" = @SocietyId AND ""FlatId"" = @FlatId
                        AND ""CycleId"" = @CycleId AND ""InvoiceGroup"" = @InvoiceGroup
                        AND DATALENGTH(""InvoiceGroup"") = DATALENGTH(@InvoiceGroup)",
                    new
                    {
                        SocietyId = societyId,
                        FlatId = flatId,
                        CycleId = cycleId,
                        InvoiceGroup = invoiceGroup
                    }, cancellationToken);
                if (existing != 0)
                {
                    items.Add(new InvoiceGenerationItem(
                        flatId, null, "Skipped", "Invoice already exists.", null));
                    continue;
                }
                var flat = await _database.QuerySingleOrDefaultAsync<FlatRow>(
                    @"SELECT ""Id"", ""SocietyId"", ""Identifier"", ""Area"",
                             ""ParkingCount"", ""UsesSharedParking"", ""OccupancyStatus""
                      FROM ""Flats"" WHERE ""SocietyId"" = @SocietyId AND ""Id"" = @FlatId",
                    new { SocietyId = societyId, FlatId = flatId },
                    cancellationToken);
                if (flat == null)
                {
                    items.Add(new InvoiceGenerationItem(
                        flatId, null, "Failed", "Flat not found.", null));
                    continue;
                }
                var occupantTypes = await _database.QueryAsync<string>(
                    @"SELECT ""Kind"" FROM ""HouseholdAssignments""
                      WHERE ""SocietyId"" = @SocietyId AND ""FlatId"" = @FlatId
                        AND ""EffectiveFrom"" <= @End
                        AND (""EffectiveUntil"" IS NULL OR ""EffectiveUntil"" >= @Start)",
                    new
                    {
                        SocietyId = societyId,
                        FlatId = flatId,
                        Start = cycle.StartDate,
                        End = cycle.EndDate
                    }, cancellationToken);
                var residentCount = await _database.ExecuteScalarAsync<int>(
                    @"SELECT MAX(CASE WHEN h.""Id"" IS NULL THEN 0 ELSE 1 END)
                             + COUNT_BIG(m.""Id"")
                      FROM ""HouseholdAssignments"" h
                      LEFT JOIN ""FamilyMembers"" m
                        ON m.""HouseholdAssignmentId"" = h.""Id""
                       AND m.""SocietyId"" = h.""SocietyId""
                       AND m.""EffectiveFrom"" <= @End
                       AND (m.""EffectiveUntil"" IS NULL OR m.""EffectiveUntil"" >= @Start)
                      WHERE h.""SocietyId"" = @SocietyId AND h.""FlatId"" = @FlatId
                        AND h.""EffectiveFrom"" <= @End
                        AND (h.""EffectiveUntil"" IS NULL OR h.""EffectiveUntil"" >= @Start)",
                    new
                    {
                        SocietyId = societyId,
                        FlatId = flatId,
                        Start = cycle.StartDate,
                        End = cycle.EndDate
                    }, cancellationToken);
                var domainFlat = new Flat
                {
                    Id = flat.Id,
                    SocietyId = flat.SocietyId,
                    Identifier = flat.Identifier,
                    Type = string.Empty,
                    Area = flat.Area,
                    ParkingCount = flat.ParkingCount,
                    UsesSharedParking = flat.UsesSharedParking,
                    OccupancyStatus = (FlatOccupancyStatus)Enum.Parse(
                        typeof(FlatOccupancyStatus), flat.OccupancyStatus)
                };
                var applicable = _workflows.ApplicableRules(
                    rules, flatId, domainFlat, new HashSet<string>(occupantTypes));
                var lines = new List<InvoiceLine>();
                decimal subtotal = 0;
                decimal tax = 0;
                foreach (var rule in applicable)
                {
                    var quantity = _workflows.Quantity(
                        rule, domainFlat, residentCount);
                    if (quantity <= 0)
                        continue;
                    var amount = _workflows.CalculateLine(
                        quantity, rule.Rate, rule.TaxRate);
                    subtotal += amount.Amount;
                    tax += amount.Tax;
                    lines.Add(new InvoiceLine
                    {
                        Id = Guid.NewGuid(),
                        SocietyId = societyId,
                        RuleId = rule.Id,
                        Category = rule.Category,
                        LineCategory = InvoiceLineCategory.Original,
                        RuleName = rule.Name,
                        RuleVersion = rule.Version,
                        Basis = rule.QuantitySource == ChargeQuantitySource.FlatArea
                            ? ChargeBasis.Area : ChargeBasis.Fixed,
                        Quantity = quantity,
                        UnitRate = rule.Rate,
                        Amount = amount.Amount,
                        TaxRate = rule.TaxRate,
                        TaxAmount = amount.Tax,
                        CreatedAt = _clock.UtcNow
                    });
                }
                if (lines.Count == 0)
                {
                    items.Add(new InvoiceGenerationItem(
                        flatId, flat.Identifier, "Skipped",
                        "No applicable charge rules.", null));
                    continue;
                }
                var societyName = await _database.ExecuteScalarAsync<string>(
                    @"SELECT ""Name"" FROM ""Societies"" WHERE ""Id"" = @SocietyId",
                    new { SocietyId = societyId }, cancellationToken);
                var recipient = await _database.QuerySingleOrDefaultAsync<RecipientRow>(
                    @"SELECT TOP (1) h.""Id"" AS ""AssignmentId"",
                             h.""PersonProfileId"", r.""FullName""
                      FROM ""HouseholdAssignments"" h
                      JOIN ""Residents"" r ON r.""Id"" = h.""PersonProfileId""
                        AND r.""SocietyId"" = h.""SocietyId""
                      WHERE h.""SocietyId"" = @SocietyId AND h.""FlatId"" = @FlatId
                        AND h.""EffectiveFrom"" <= @AsOf
                        AND (h.""EffectiveUntil"" IS NULL OR h.""EffectiveUntil"" >= @AsOf)
                      ORDER BY h.""EffectiveFrom"" DESC",
                    new
                    {
                        SocietyId = societyId,
                        FlatId = flatId,
                        AsOf = _clock.IndiaToday().ToDateTime()
                    }, cancellationToken);
                if (_workflows.RequiresPrimaryResident(domainFlat))
                {
                    if (recipient == null)
                    {
                        items.Add(new InvoiceGenerationItem(
                            flatId, flat.Identifier, "Failed",
                            "The occupied flat has no active primary resident.", null));
                        continue;
                    }
                }
                var invoice = new Invoice
                {
                    Id = Guid.NewGuid(),
                    SocietyId = societyId,
                    FlatId = flatId,
                    CycleId = cycleId,
                    InvoiceGroup = invoiceGroup,
                    IssueDate = _clock.IndiaToday(),
                    DueDate = cycle.DueDate,
                    Status = InvoiceStatus.Issued,
                    Subtotal = subtotal,
                    TaxTotal = tax,
                    Total = subtotal + tax,
                    Currency = "INR",
                    CreatedAt = _clock.UtcNow,
                    CreatedBy = actorId,
                    RecipientType = _workflows.RecipientType(domainFlat),
                    RecipientName = recipient == null
                        ? societyName
                        : recipient.FullName,
                    RecipientPersonProfileId = recipient == null
                        ? null
                        : (Guid?)recipient.PersonProfileId,
                    RecipientAssignmentId = recipient == null
                        ? null
                        : (Guid?)recipient.AssignmentId,
                    RecipientResolvedAt = _clock.UtcNow
                };
                foreach (var line in lines)
                    line.InvoiceId = invoice.Id;
                await AddInvoiceAsync(invoice, lines, cancellationToken);
                await _advanceAllocator.ApplyToInvoiceAsync(
                    actorId, traceId, invoice.Id, societyId, flatId, cancellationToken);
                StageAudit(actorId, traceId, "Create", "Invoice",
                    societyId, invoice.Id);
                items.Add(new InvoiceGenerationItem(
                    flatId, flat.Identifier, "Created", null, invoice.Id));
                created++;
            }
            await _database.FlushAuditAsync(cancellationToken);
            return new InvoiceGenerationResult(
                items, created,
                items.Count(item => item.Status == "Skipped"),
                items.Count(item => item.Status == "Failed"));
        }

        public async Task<PenaltyProjection> ProjectAsync(
            Guid societyId, Guid invoiceId, CivilDate asOfDate,
            CancellationToken cancellationToken)
        {
            var invoice = await LoadInvoiceAsync(
                societyId, invoiceId, cancellationToken);
            if (invoice == null)
                return new PenaltyProjection(0, 0, 0, 0, 0, 0, 0, asOfDate);
            var rows = await _database.QueryAsync<PenaltyPolicyRow>(
                @"SELECT ""Id"", ""MonthlyAmount"", ""TaxRate"",
                         ""EffectiveFrom"", ""EffectiveUntil""
                  FROM ""PenaltyPolicies"" WHERE ""SocietyId"" = @SocietyId",
                new { SocietyId = societyId }, cancellationToken);
            var settled = await _database.QuerySingleOrDefaultAsync<PenaltySettledRow>(
                @"SELECT COALESCE(SUM(""Amount""), 0) AS ""Amount"",
                         COALESCE(SUM(""TaxAmount""), 0) AS ""Tax""
                  FROM ""PenaltySettlements""
                  WHERE ""SocietyId"" = @SocietyId AND ""InvoiceId"" = @InvoiceId
                    AND ""ReversedAt"" IS NULL",
                new { SocietyId = societyId, InvoiceId = invoiceId },
                cancellationToken) ?? new PenaltySettledRow();
            return _workflows.CalculatePenalty(
                invoice.DueDate, asOfDate, asOfDate,
                rows.Select(row => new PenaltyPolicyWindow(
                    row.Id, row.MonthlyAmount, row.TaxRate,
                    CivilDate.FromDateTime(row.EffectiveFrom),
                    ToNullableDate(row.EffectiveUntil))).ToList(),
                settled.Amount, settled.Tax);
        }

        public async Task<PenaltyPolicyRecord> GetPolicyAsync(
            Guid societyId, CancellationToken cancellationToken)
        {
            var row = await _database.QuerySingleOrDefaultAsync<PenaltyPolicyRow>(
                @"SELECT TOP (1) ""Id"", ""MonthlyAmount"", ""TaxRate"",
                         ""EffectiveFrom"", ""EffectiveUntil""
                  FROM ""PenaltyPolicies""
                  WHERE ""SocietyId"" = @SocietyId
                    AND ""EffectiveFrom"" <= @Today
                    AND (""EffectiveUntil"" IS NULL OR ""EffectiveUntil"" >= @Today)
                  ORDER BY ""EffectiveFrom"" DESC",
                new { SocietyId = societyId, Today = _clock.IndiaToday() }, cancellationToken);
            return row == null ? null : new PenaltyPolicyRecord(
                row.MonthlyAmount, row.TaxRate,
                CivilDate.FromDateTime(row.EffectiveFrom),
                ToNullableDate(row.EffectiveUntil));
        }

        public async Task<PenaltyPolicyRecord> SetPolicyAsync(
            string actorId, string traceId, Guid societyId,
            UpsertPenaltyPolicy request, CancellationToken cancellationToken)
        {
            _workflows.ValidatePenaltyPolicy(request);
            await _database.AcquireFinancialLockAsync(
                FinancialLockResource.PenaltyPolicy(societyId), cancellationToken);
            var latest = await _database.QuerySingleOrDefaultAsync<PenaltyPolicyRow>(
                    @"SELECT TOP (1) ""Id"", ""MonthlyAmount"", ""TaxRate"",
                             ""EffectiveFrom"", ""EffectiveUntil""
                      FROM ""PenaltyPolicies"" WHERE ""SocietyId"" = @SocietyId
                      ORDER BY ""EffectiveFrom"" DESC",
                    new { SocietyId = societyId }, cancellationToken);
            if (latest != null && request.EffectiveFrom < CivilDate.FromDateTime(latest.EffectiveFrom))
                throw new BillingValidationException(
                    "Penalty policy changes cannot precede the latest effective policy.");
            if (await _database.ExecuteScalarAsync<int>(
                    @"SELECT COUNT(*) FROM ""PenaltyPolicies""
                          WHERE ""SocietyId"" = @SocietyId AND ""EffectiveFrom"" = @EffectiveFrom",
                    new { SocietyId = societyId, request.EffectiveFrom }, cancellationToken) != 0)
                throw new BillingValidationException(
                    "A penalty policy already starts on the requested effective date.");
            if (latest != null && !latest.EffectiveUntil.HasValue)
            {
                await _database.ExecuteAsync(
                    @"UPDATE ""PenaltyPolicies""
                      SET ""EffectiveUntil"" = @EffectiveUntil
                      WHERE ""Id"" = @Id AND ""SocietyId"" = @SocietyId",
                    new
                    {
                        EffectiveUntil = request.EffectiveFrom.AddDays(-1),
                        SocietyId = societyId,
                        latest.Id
                    }, cancellationToken);
            }
            var id = Guid.NewGuid();
            await _database.ExecuteAsync(
                @"INSERT INTO ""PenaltyPolicies""
                      (""Id"", ""SocietyId"", ""MonthlyAmount"", ""TaxRate"",
                       ""EffectiveFrom"", ""EffectiveUntil"", ""CreatedAt"", ""CreatedBy"")
                      VALUES (@Id, @SocietyId, @MonthlyAmount, @TaxRate,
                              @EffectiveFrom, NULL, @CreatedAt, @CreatedBy)",
                new
                {
                    Id = id,
                    SocietyId = societyId,
                    request.MonthlyAmount,
                    request.TaxRate,
                    request.EffectiveFrom,
                    CreatedAt = _clock.UtcNow,
                    CreatedBy = Guid.Parse(actorId)
                }, cancellationToken);
            StageAudit(actorId, traceId, "Update", "PenaltyPolicy",
                societyId, id);
            return new PenaltyPolicyRecord(
                request.MonthlyAmount, request.TaxRate,
                request.EffectiveFrom, null);
        }

        public async Task<decimal> SettleAsync(
            string actorId, Guid societyId, Guid invoiceId, Guid paymentId,
            decimal available, CivilDate paymentDate,
            PaymentAllocationSource source, CancellationToken cancellationToken)
        {
            if (available <= 0)
                return 0;
            var projection = await ProjectAsync(
                societyId, invoiceId, paymentDate, cancellationToken);
            var amount = Math.Min(available, projection.Due);
            if (amount <= 0)
                return 0;
            var tax = projection.Due > 0
                ? _workflows.RoundCurrency(amount * projection.Tax / projection.Due)
                : 0;
            var principal = amount - tax;
            await _database.ExecuteAsync(
                @"INSERT INTO ""PenaltySettlements""
                  (""Id"", ""SocietyId"", ""InvoiceId"", ""PaymentId"",
                   ""SettlementDate"", ""Amount"", ""TaxAmount"", ""Source"", ""CreatedAt"")
                  VALUES (@Id, @SocietyId, @InvoiceId, @PaymentId,
                          @SettlementDate, @Amount, @TaxAmount, @Source, @CreatedAt)",
                new
                {
                    Id = Guid.NewGuid(),
                    SocietyId = societyId,
                    InvoiceId = invoiceId,
                    PaymentId = paymentId,
                    SettlementDate = paymentDate,
                    Amount = principal,
                    TaxAmount = tax,
                    Source = source.ToString(),
                    CreatedAt = _clock.UtcNow
                }, cancellationToken);
            return amount;
        }

        public Task ReverseSettlementAsync(
            Guid societyId, Guid paymentId, CancellationToken cancellationToken)
        {
            return _database.ExecuteAsync(
                @"UPDATE ""PenaltySettlements"" SET ""ReversedAt"" = @ReversedAt
                  WHERE ""SocietyId"" = @SocietyId AND ""PaymentId"" = @PaymentId
                    AND ""ReversedAt"" IS NULL",
                new
                {
                    SocietyId = societyId,
                    PaymentId = paymentId,
                    ReversedAt = _clock.UtcNow
                }, cancellationToken);
        }

        public async Task<InvoicePaymentRequestAvailability> EnsureCurrentAsync(
            Guid societyId, InvoiceDetail invoice, CancellationToken cancellationToken)
        {
            if (invoice == null)
                throw new ArgumentNullException(nameof(invoice));
            await _database.BeginAsync(cancellationToken);
            try
            {
                await _database.AcquireFinancialLockAsync(
                    FinancialLockResource.Flat(invoice.FlatId), cancellationToken);
                await _database.AcquireFinancialLockAsync(
                    FinancialLockResource.PaymentRequest(societyId, invoice.Id), cancellationToken);
                var persisted = await LoadInvoiceAsync(societyId, invoice.Id, cancellationToken);
                if (persisted == null || persisted.FlatId != invoice.FlatId)
                    throw new BillingValidationException(
                        "The invoice does not belong to this society.");
                var current = await _database
                    .QuerySingleOrDefaultAsync<InvoiceRequestRow>(
                    @"SELECT TOP (1) ""Id"", ""InvoiceId"", ""SocietyId"", ""Reference"", ""Amount"",
                             ""Currency"", ""RecipientVpa"", ""IsCurrent"", ""CreatedAt""
                      FROM ""InvoicePaymentRequests""
                      WHERE ""SocietyId"" = @SocietyId
                        AND ""InvoiceId"" = @InvoiceId AND ""IsCurrent"" = 1
                      ORDER BY ""CreatedAt"" DESC",
                    new { SocietyId = societyId, InvoiceId = invoice.Id },
                    cancellationToken);
                var amount = _workflows.RoundCurrency(
                    await OriginalOutstandingAsync(societyId, invoice.Id, cancellationToken) +
                    (await ProjectAsync(societyId, invoice.Id, _clock.IndiaToday(), cancellationToken)).Due);
                string unavailable = null;
                if (persisted.Status == InvoiceStatus.Cancelled ||
                    persisted.Status == InvoiceStatus.Paid || amount <= 0)
                    unavailable = "invoice-not-payable";
                else if (string.IsNullOrWhiteSpace(_recipientVpa))
                    unavailable = "vpa-not-configured";
                else if (!_workflows.IsValidVpa(_recipientVpa))
                    unavailable = "vpa-invalid";
                if (unavailable != null)
                {
                    await SupersedeCurrentAsync(
                        societyId, invoice.Id, cancellationToken);
                    await _database.CommitAsync(cancellationToken);
                    return new InvoicePaymentRequestAvailability(
                        false, unavailable, null);
                }
                if (current != null &&
                    current.Amount == amount &&
                    current.Currency == invoice.Currency &&
                    current.RecipientVpa == _recipientVpa)
                {
                    await _database.CommitAsync(cancellationToken);
                    return AvailablePaymentRequest(current, invoice.SocietyName);
                }
                await SupersedeCurrentAsync(
                    societyId, invoice.Id, cancellationToken);
                current = new InvoiceRequestRow
                {
                    Id = Guid.NewGuid(),
                    SocietyId = societyId,
                    InvoiceId = invoice.Id,
                    Reference = BuildReference(),
                    Amount = amount,
                    Currency = "INR",
                    RecipientVpa = _recipientVpa,
                    IsCurrent = true,
                    CreatedAt = _clock.UtcNow
                };
                await _database.ExecuteAsync(
                    @"INSERT INTO ""InvoicePaymentRequests""
                      (""Id"", ""SocietyId"", ""InvoiceId"", ""Reference"", ""Amount"",
                       ""Currency"", ""RecipientVpa"", ""IsCurrent"", ""CreatedAt"")
                      VALUES (@Id, @SocietyId, @InvoiceId, @Reference, @Amount,
                              @Currency, @RecipientVpa, 1, @CreatedAt)",
                    current, cancellationToken);
                await _database.CommitAsync(cancellationToken);
                return AvailablePaymentRequest(current, invoice.SocietyName);
            }
            catch
            {
                await _database.RollbackAsync(CancellationToken.None);
                throw;
            }
        }

        private InvoicePaymentRequestAvailability AvailablePaymentRequest(
            InvoiceRequestRow current, string societyName)
        {
            var uri = _workflows.BuildPaymentUri(
                current.RecipientVpa, societyName,
                _workflows.FormatAmount(current.Amount), current.Reference,
                current.InvoiceId);
            using (var generator = new QRCodeGenerator())
            using (var data = generator.CreateQrCode(uri, QRCodeGenerator.ECCLevel.Q))
            using (var qr = new SvgQRCode(data))
            {
                return new InvoicePaymentRequestAvailability(
                    true, null,
                    new InvoicePaymentRequestRecord(
                        current.Id, current.InvoiceId, current.Reference,
                        _workflows.FormatAmount(current.Amount), current.Currency,
                        current.RecipientVpa, uri, qr.GetGraphic(4)));
            }
        }

        private Task SupersedeCurrentAsync(
            Guid societyId, Guid invoiceId, CancellationToken cancellationToken)
        {
            return _database.ExecuteAsync(
                @"UPDATE ""InvoicePaymentRequests""
                  SET ""IsCurrent"" = 0, ""SupersededAt"" = @SupersededAt
                  WHERE ""SocietyId"" = @SocietyId AND ""InvoiceId"" = @InvoiceId
                    AND ""IsCurrent"" = 1",
                new
                {
                    SocietyId = societyId,
                    InvoiceId = invoiceId,
                    SupersededAt = _clock.UtcNow
                }, cancellationToken);
        }

        public async Task<InvoicePaymentReferenceRecord> GetByReferenceAsync(
            Guid societyId, string reference, CancellationToken cancellationToken)
        {
            var row = await _database.QuerySingleOrDefaultAsync<InvoiceRequestReferenceRow>(
                @"SELECT r.""Id"" AS ""RequestId"", r.""InvoiceId"", i.""FlatId"",
                         r.""Reference"", r.""Amount"", r.""Currency"",
                         r.""RecipientVpa"", r.""IsCurrent"", r.""CreatedAt""
                  FROM ""InvoicePaymentRequests"" r WITH (READCOMMITTED)
                  JOIN ""Invoices"" i ON i.""Id"" = r.""InvoiceId""
                    AND i.""SocietyId"" = r.""SocietyId""
                  WHERE r.""SocietyId"" = @SocietyId AND r.""Reference"" = @Reference
                    AND DATALENGTH(r.""Reference"") = DATALENGTH(@Reference)",
                new { SocietyId = societyId, Reference = reference },
                cancellationToken);
            return row == null ? null : new InvoicePaymentReferenceRecord(
                row.RequestId, row.InvoiceId, row.FlatId, row.Reference,
                row.Amount.ToString("0.00", CultureInfo.InvariantCulture),
                row.Currency, row.RecipientVpa, row.IsCurrent, row.CreatedAt);
        }

        private async Task<decimal> OriginalOutstandingAsync(
            Guid societyId, Guid invoiceId, CancellationToken cancellationToken)
        {
            var row = await _database.QuerySingleAsync<OutstandingRow>(
                @"SELECT i.""Total"" AS ""Total"",
                         COALESCE(SUM(a.""LineAmount"" + a.""TaxAmount""), 0) +
                         COALESCE((SELECT SUM(r.""LineAmount"" + r.""TaxAmount"")
                                   FROM ""FinancialAdjustmentAllocations"" r
                                   WHERE r.""InvoiceId"" = i.""Id""
                                     AND r.""SocietyId"" = i.""SocietyId""), 0)
                           AS ""Allocated""
                  FROM ""Invoices"" i
                  LEFT JOIN ""PaymentAllocations"" a ON a.""InvoiceId"" = i.""Id""
                    AND a.""SocietyId"" = i.""SocietyId""
                  WHERE i.""Id"" = @InvoiceId AND i.""SocietyId"" = @SocietyId
                  GROUP BY i.""Id"", i.""SocietyId"", i.""Total""",
                new { InvoiceId = invoiceId, SocietyId = societyId },
                cancellationToken);
            return Math.Max(0, row.Total - row.Allocated);
        }

        private async Task<Invoice> LoadInvoiceAsync(
            Guid societyId, Guid invoiceId, CancellationToken cancellationToken)
        {
            var row = await _database.QuerySingleOrDefaultAsync<InvoiceRow>(
                @"SELECT ""Id"", ""SocietyId"", ""FlatId"", ""CycleId"", ""InvoiceGroup"",
                         ""IssueDate"", ""DueDate"", ""Status"", ""Subtotal"", ""TaxTotal"",
                         ""Total"", ""Currency"", ""CreatedAt"",
                         LOWER(CONVERT(nvarchar(36), ""CreatedBy"")) AS ""CreatedBy"",
                         ""RecipientType"", ""RecipientName"", ""RecipientPersonProfileId"",
                         ""RecipientAssignmentId"", ""RecipientResolvedAt""
                  FROM ""Invoices"" WHERE ""Id"" = @InvoiceId AND ""SocietyId"" = @SocietyId",
                new { InvoiceId = invoiceId, SocietyId = societyId },
                cancellationToken);
            return ToInvoice(row);
        }

        private async Task<BillingCycle> LoadCycleAsync(
            Guid societyId, Guid cycleId, CancellationToken cancellationToken)
        {
            var row = await _database.QuerySingleOrDefaultAsync<BillingCycleRow>(
                @"SELECT ""Id"", ""SocietyId"", ""Name"", ""StartDate"", ""EndDate"",
                         ""DueDate"", ""CreatedAt"", LOWER(CONVERT(nvarchar(36), ""CreatedBy"")) AS ""CreatedBy""
                  FROM ""BillingCycles"" WHERE ""Id"" = @CycleId AND ""SocietyId"" = @SocietyId",
                new { CycleId = cycleId, SocietyId = societyId },
                cancellationToken);
            return ToCycle(row);
        }

        private async Task<IReadOnlyList<InvoicePaymentRequest>> LoadInvoicePaymentRequestsAsync(
            Guid societyId, Guid invoiceId, CancellationToken cancellationToken)
        {
            var rows = await _database.QueryAsync<InvoiceRequestRow>(
                @"SELECT ""Id"", ""SocietyId"", ""InvoiceId"", ""Reference"", ""Amount"",
                         ""Currency"", ""RecipientVpa"", ""IsCurrent"", ""CreatedAt""
                  FROM ""InvoicePaymentRequests""
                  WHERE ""InvoiceId"" = @InvoiceId AND (@SocietyId = '00000000-0000-0000-0000-000000000000'
                         OR ""SocietyId"" = @SocietyId)
                  ORDER BY ""CreatedAt"" DESC",
                new { SocietyId = societyId, InvoiceId = invoiceId },
                cancellationToken);
            return rows.Select(ToInvoicePaymentRequest).ToList();
        }

        private async Task ExecuteAsync(
            string sql, object parameters, CancellationToken cancellationToken)
        {
            if (await _database.ExecuteAsync(sql, parameters, cancellationToken) != 1)
                throw new InvalidOperationException(
                    "The expected billing database change was not made.");
        }

        private void StageAudit(
            string actorId, string traceId, string action, string resource,
            Guid societyId, Guid resourceId)
        {
            _audit.Stage(new AuditEvent
            {
                Id = Guid.NewGuid(),
                ActorId = actorId,
                SocietyId = societyId,
                Action = action,
                ResourceType = resource,
                ResourceId = resourceId,
                OccurredAt = _clock.UtcNow,
                Outcome = AuditOutcome.Succeeded,
                TraceId = traceId
            });
        }

        private static ChargeRule ToChargeRule(ChargeRuleRow row)
        {
            if (row == null)
                return null;
            return new ChargeRule
            {
                Id = row.Id,
                SocietyId = row.SocietyId,
                FlatId = row.FlatId,
                Name = row.Name,
                Category = row.Category,
                Basis = (ChargeBasis)Enum.Parse(typeof(ChargeBasis), row.Basis),
                Rate = row.Rate,
                TaxRate = row.TaxRate,
                InvoiceGroup = row.InvoiceGroup,
                Applicability = (ChargeApplicability)Enum.Parse(
                    typeof(ChargeApplicability), row.Applicability),
                QuantitySource = (ChargeQuantitySource)Enum.Parse(
                    typeof(ChargeQuantitySource), row.QuantitySource),
                EffectiveFrom = CivilDate.FromDateTime(row.EffectiveFrom),
                EffectiveUntil = ToNullableDate(row.EffectiveUntil),
                Version = row.Version,
                CreatedAt = row.CreatedAt,
                CreatedBy = row.CreatedBy
            };
        }

        private static ChargeRuleRecord ToRecord(ChargeRule rule)
        {
            return new ChargeRuleRecord(
                rule.Id, rule.Name, rule.Category, rule.Basis.ToString(),
                rule.Rate, rule.TaxRate, rule.EffectiveFrom, rule.EffectiveUntil,
                rule.FlatId, rule.Version, rule.InvoiceGroup,
                rule.Applicability.ToString(), rule.QuantitySource.ToString());
        }

        private static ChargeRuleRecord ToRecord(ChargeRuleRow row)
        {
            return ToRecord(ToChargeRule(row));
        }

        private static BillingCycle ToCycle(BillingCycleRow row)
        {
            if (row == null)
                return null;
            return new BillingCycle
            {
                Id = row.Id,
                SocietyId = row.SocietyId,
                Name = row.Name,
                StartDate = CivilDate.FromDateTime(row.StartDate),
                EndDate = CivilDate.FromDateTime(row.EndDate),
                DueDate = CivilDate.FromDateTime(row.DueDate),
                CreatedAt = row.CreatedAt,
                CreatedBy = row.CreatedBy
            };
        }

        private static Invoice ToInvoice(InvoiceRow row)
        {
            if (row == null)
                return null;
            return new Invoice
            {
                Id = row.Id,
                SocietyId = row.SocietyId,
                FlatId = row.FlatId,
                CycleId = row.CycleId,
                InvoiceGroup = row.InvoiceGroup,
                IssueDate = CivilDate.FromDateTime(row.IssueDate),
                DueDate = CivilDate.FromDateTime(row.DueDate),
                Status = (InvoiceStatus)Enum.Parse(typeof(InvoiceStatus), row.Status),
                Subtotal = row.Subtotal,
                TaxTotal = row.TaxTotal,
                Total = row.Total,
                Currency = row.Currency,
                CreatedAt = row.CreatedAt,
                CreatedBy = row.CreatedBy,
                RecipientType = (InvoiceRecipientType)Enum.Parse(
                    typeof(InvoiceRecipientType), row.RecipientType),
                RecipientName = row.RecipientName,
                RecipientPersonProfileId = row.RecipientPersonProfileId,
                RecipientAssignmentId = row.RecipientAssignmentId,
                RecipientResolvedAt = row.RecipientResolvedAt
            };
        }

        private static InvoicePaymentRequest ToInvoicePaymentRequest(
            InvoiceRequestRow row)
        {
            return new InvoicePaymentRequest
            {
                Id = row.Id,
                SocietyId = row.SocietyId,
                InvoiceId = row.InvoiceId,
                Reference = row.Reference,
                Amount = row.Amount,
                Currency = row.Currency,
                RecipientVpa = row.RecipientVpa,
                IsCurrent = row.IsCurrent,
                CreatedAt = row.CreatedAt
            };
        }

        private static CivilDate? ToNullableDate(DateTime? value)
        {
            return value.HasValue
                ? CivilDate.FromDateTime(value.Value)
                : (CivilDate?)null;
        }

        private static string BuildReference()
        {
            return Guid.NewGuid().ToString("N").Substring(0, 24).ToUpperInvariant();
        }

        private static string AmountInWords(decimal amount)
        {
            return amount.ToString("0.00", CultureInfo.InvariantCulture) + " Indian Rupees";
        }

        private sealed class ChargeRuleRow
        {
            public Guid Id { get; set; }
            public Guid SocietyId { get; set; }
            public Guid? FlatId { get; set; }
            public string Name { get; set; }
            public string Category { get; set; }
            public string Basis { get; set; }
            public decimal Rate { get; set; }
            public decimal TaxRate { get; set; }
            public string InvoiceGroup { get; set; }
            public string Applicability { get; set; }
            public string QuantitySource { get; set; }
            public DateTime EffectiveFrom { get; set; }
            public DateTime? EffectiveUntil { get; set; }
            public int Version { get; set; }
            public DateTimeOffset CreatedAt { get; set; }
            public string CreatedBy { get; set; }
        }

        private sealed class RecipientRow
        {
            public Guid AssignmentId { get; set; }
            public Guid PersonProfileId { get; set; }
            public string FullName { get; set; }
        }

        private sealed class BillingCycleRow
        {
            public Guid Id { get; set; }
            public Guid SocietyId { get; set; }
            public string Name { get; set; }
            public DateTime StartDate { get; set; }
            public DateTime EndDate { get; set; }
            public DateTime DueDate { get; set; }
            public DateTimeOffset CreatedAt { get; set; }
            public string CreatedBy { get; set; }
        }

        private sealed class InvoiceRow
        {
            public Guid Id { get; set; }
            public Guid SocietyId { get; set; }
            public Guid FlatId { get; set; }
            public Guid CycleId { get; set; }
            public string InvoiceGroup { get; set; }
            public DateTime IssueDate { get; set; }
            public DateTime DueDate { get; set; }
            public string Status { get; set; }
            public decimal Subtotal { get; set; }
            public decimal TaxTotal { get; set; }
            public decimal Total { get; set; }
            public string Currency { get; set; }
            public DateTimeOffset CreatedAt { get; set; }
            public string CreatedBy { get; set; }
            public string RecipientType { get; set; }
            public string RecipientName { get; set; }
            public Guid? RecipientPersonProfileId { get; set; }
            public Guid? RecipientAssignmentId { get; set; }
            public DateTimeOffset RecipientResolvedAt { get; set; }
        }

        private sealed class InvoiceContextRow
        {
            public string FlatIdentifier { get; set; }
            public string CycleName { get; set; }
            public DateTime StartDate { get; set; }
            public DateTime EndDate { get; set; }
            public string SocietyName { get; set; }
            public string SocietyAddress { get; set; }
        }

        private sealed class InvoiceLineRow
        {
            public Guid Id { get; set; }
            public string Category { get; set; }
            public string LineCategory { get; set; }
            public string RuleName { get; set; }
            public int RuleVersion { get; set; }
            public string Basis { get; set; }
            public decimal Quantity { get; set; }
            public decimal UnitRate { get; set; }
            public decimal Amount { get; set; }
            public decimal TaxRate { get; set; }
            public decimal TaxAmount { get; set; }
        }

        private sealed class InvoiceSummaryRow
        {
            public Guid Id { get; set; }
            public Guid FlatId { get; set; }
            public string FlatIdentifier { get; set; }
            public Guid CycleId { get; set; }
            public string CycleName { get; set; }
            public DateTime IssueDate { get; set; }
            public DateTime DueDate { get; set; }
            public string Status { get; set; }
            public decimal Total { get; set; }
            public string Currency { get; set; }
            public string InvoiceGroup { get; set; }
        }

        private sealed class FlatRow
        {
            public Guid Id { get; set; }
            public Guid SocietyId { get; set; }
            public string Identifier { get; set; }
            public decimal Area { get; set; }
            public int ParkingCount { get; set; }
            public bool UsesSharedParking { get; set; }
            public string OccupancyStatus { get; set; }
        }

        private sealed class PenaltyPolicyRow
        {
            public Guid Id { get; set; }
            public decimal MonthlyAmount { get; set; }
            public decimal TaxRate { get; set; }
            public DateTime EffectiveFrom { get; set; }
            public DateTime? EffectiveUntil { get; set; }
        }

        private sealed class PenaltySettledRow
        {
            public decimal Amount { get; set; }
            public decimal Tax { get; set; }
        }

        private sealed class OutstandingRow
        {
            public decimal Total { get; set; }
            public decimal Allocated { get; set; }
        }

        private sealed class InvoiceRequestRow
        {
            public Guid Id { get; set; }
            public Guid SocietyId { get; set; }
            public Guid InvoiceId { get; set; }
            public string Reference { get; set; }
            public decimal Amount { get; set; }
            public string Currency { get; set; }
            public string RecipientVpa { get; set; }
            public bool IsCurrent { get; set; }
            public DateTimeOffset CreatedAt { get; set; }
        }

        private sealed class InvoiceRequestReferenceRow
        {
            public Guid RequestId { get; set; }
            public Guid InvoiceId { get; set; }
            public Guid FlatId { get; set; }
            public string Reference { get; set; }
            public decimal Amount { get; set; }
            public string Currency { get; set; }
            public string RecipientVpa { get; set; }
            public bool IsCurrent { get; set; }
            public DateTimeOffset CreatedAt { get; set; }
        }
    }
}
