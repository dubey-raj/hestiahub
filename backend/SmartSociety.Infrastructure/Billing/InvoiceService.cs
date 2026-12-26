using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SmartSociety.Application.Auditing;
using SmartSociety.Application.Billing;
using SmartSociety.Application.Finance;
using SmartSociety.Application.Infrastructure;
using SmartSociety.Domain.Auditing;
using SmartSociety.Domain.Billing;
using SmartSociety.Domain.Residents;
using SmartSociety.Domain.Notifications;
using SmartSociety.Domain.Societies;
using SmartSociety.Application.Payments;
using SmartSociety.Infrastructure.Documents;
using SmartSociety.Infrastructure.Finance;
using SmartSociety.Infrastructure.Persistence;

namespace SmartSociety.Infrastructure.Billing;

public sealed class InvoiceService(
    SocietyDbContext db, SmartSociety.Application.Auditing.IAuditWriter audit, IAdvanceAllocator advanceAllocator,
    IPenaltyCalculator penalties, IInvoicePaymentRequestService paymentRequests,
    IClock clock, BillingWorkflows workflows)
    : IInvoiceService
{
    public Task<CollectionPage<ChargeRuleRecord>> ListChargeRulesAsync(
        Guid societyId, int page, int pageSize, CancellationToken cancellationToken) =>
        PageAsync(
            db.ChargeRules.AsNoTracking().Where(item => item.SocietyId == societyId)
                .OrderBy(item => item.Category).ThenBy(item => item.Name).ThenBy(item => item.Id)
                .Select(item => Project(item)),
            page, pageSize, cancellationToken);

    public async Task<ChargeRuleRecord> CreateChargeRuleAsync(
        string actorId, string traceId, Guid societyId, CreateChargeRule request,
        CancellationToken cancellationToken)
    {
        var validated = workflows.ValidateChargeRule(request);
        request = validated.Input;
        var basis = validated.Basis;
        var applicability = validated.Applicability;
        var quantitySource = validated.QuantitySource;
        var category = request.Category.Trim();

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await LockAsync(FinancialLockResource.ChargeRules(societyId), cancellationToken);
        if (request.FlatId is not null && !await db.Flats.AnyAsync(
                item => item.Id == request.FlatId && item.SocietyId == societyId, cancellationToken))
            throw new BillingValidationException("The flat does not belong to this society.");
        if (await db.ChargeRules.AnyAsync(item =>
                item.SocietyId == societyId && item.Category == category &&
                EF.Functions.DataLength(item.Category) == EF.Functions.DataLength(category) &&
                item.FlatId == request.FlatId && item.EffectiveFrom <= (request.EffectiveUntil ?? CivilDate.MaxValue) &&
                (item.EffectiveUntil ?? CivilDate.MaxValue) >= request.EffectiveFrom, cancellationToken))
            throw new BillingValidationException("An overlapping effective rule exists for this category.");

        var item = new ChargeRule
        {
            Id = Guid.NewGuid(), SocietyId = societyId, FlatId = request.FlatId,
            Name = request.Name.Trim(), Category = category, Basis = basis,
            Rate = request.Rate, TaxRate = request.TaxRate, EffectiveFrom = request.EffectiveFrom,
            EffectiveUntil = request.EffectiveUntil, Version = 1,
            InvoiceGroup = request.InvoiceGroup.Trim(), Applicability = applicability,
            QuantitySource = quantitySource,
            CreatedAt = clock.UtcNow, CreatedBy = actorId
        };
        db.ChargeRules.Add(item);
        await StageAndSave(actorId, traceId, "Create", "ChargeRule", societyId, item.Id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Project(item);
    }

    public Task<CollectionPage<BillingCycleRecord>> ListBillingCyclesAsync(
        Guid societyId, int page, int pageSize, CancellationToken cancellationToken) =>
        PageAsync(
            db.BillingCycles.AsNoTracking().Where(item => item.SocietyId == societyId)
                .OrderByDescending(item => item.StartDate).ThenBy(item => item.Id)
                .Select(item => new BillingCycleRecord(
                    item.Id, item.Name, item.StartDate, item.EndDate, item.DueDate)),
            page, pageSize, cancellationToken);

    public async Task<BillingCycleRecord> CreateBillingCycleAsync(
        string actorId, string traceId, Guid societyId, CreateBillingCycle request,
        CancellationToken cancellationToken)
    {
        request = workflows.ValidateBillingCycle(request);
        var name = request.Name.Trim();

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await LockAsync(FinancialLockResource.BillingCycles(societyId), cancellationToken);
        if (await db.BillingCycles.AnyAsync(item =>
                item.SocietyId == societyId &&
                (item.Name == name && EF.Functions.DataLength(item.Name) == EF.Functions.DataLength(name) ||
                 item.StartDate <= request.EndDate && item.EndDate >= request.StartDate), cancellationToken))
            throw new BillingValidationException("The billing cycle name or period is already in use.");

        var item = new BillingCycle
        {
            Id = Guid.NewGuid(), SocietyId = societyId, Name = name,
            StartDate = request.StartDate, EndDate = request.EndDate, DueDate = request.DueDate,
            CreatedAt = clock.UtcNow, CreatedBy = actorId
        };
        db.BillingCycles.Add(item);
        await StageAndSave(actorId, traceId, "Create", "BillingCycle", societyId, item.Id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new BillingCycleRecord(
            item.Id, item.Name, item.StartDate, item.EndDate, item.DueDate);
    }

    public async Task<InvoiceDetail?> GetInvoiceAsync(
        Guid societyId, Guid invoiceId, CancellationToken cancellationToken)
    {
        var invoice = await db.Invoices.AsNoTracking().SingleOrDefaultAsync(
            item => item.Id == invoiceId && item.SocietyId == societyId, cancellationToken);
        if (invoice is null)
            return null;
        var flat = await db.Flats.AsNoTracking().Where(item =>
            item.Id == invoice.FlatId && item.SocietyId == societyId)
            .Select(item => item.Identifier).SingleAsync(cancellationToken);
        var cycle = await db.BillingCycles.AsNoTracking().Where(item =>
            item.Id == invoice.CycleId && item.SocietyId == societyId)
            .Select(item => new { item.Name, item.StartDate, item.EndDate })
            .SingleAsync(cancellationToken);
        var society = await db.Societies.AsNoTracking().Where(item => item.Id == societyId)
            .Select(item => new { item.Name, item.Address }).SingleAsync(cancellationToken);
        var ownerNames = new List<string> { invoice.RecipientName };
        var lines = await db.InvoiceLines.AsNoTracking()
            .Where(item => item.InvoiceId == invoice.Id && item.SocietyId == societyId)
            .OrderBy(item => item.Category).ThenBy(item => item.Id)
            .Select(item => new InvoiceLineRecord(
                item.Id, item.Category, item.LineCategory.ToString(), item.RuleName, item.RuleVersion, item.Basis.ToString(),
                item.Quantity, item.UnitRate, item.Amount, item.TaxRate, item.TaxAmount))
            .ToListAsync(cancellationToken);
        var penalty = await penalties.ProjectAsync(societyId, invoice.Id, IndiaToday(), cancellationToken);
        var originalOutstanding = await OriginalOutstandingAsync(
            societyId, invoice.Id, cancellationToken);
        var displayStatus = workflows.DisplayStatus(
            invoice.Status, originalOutstanding, penalty.Due);
        return new InvoiceDetail(
            invoice.Id, invoice.FlatId, flat, ownerNames, society.Name, society.Address,
            invoice.CycleId, cycle.Name, cycle.StartDate, cycle.EndDate, invoice.IssueDate,
            invoice.DueDate, displayStatus, invoice.Subtotal, invoice.TaxTotal,
            invoice.Total, originalOutstanding, penalty.Due, originalOutstanding + penalty.Due,
            invoice.Currency,
            SocietyDocumentPdf.AmountInWords(originalOutstanding + penalty.Due, invoice.Currency),
            invoice.InvoiceGroup, penalty, lines);
    }

    public async Task<CollectionPage<InvoiceSummary>> ListInvoicesAsync(
        string userId, IReadOnlyList<string> roles, Guid societyId, InvoiceListFilter filter,
        CancellationToken cancellationToken)
    {
        workflows.ValidateFilter(filter);
        var privileged = workflows.IsPrivileged(roles);
        var query =
            from invoice in db.Invoices.AsNoTracking()
            join flat in db.Flats.AsNoTracking()
                on new { invoice.FlatId, invoice.SocietyId }
                equals new { FlatId = flat.Id, SocietyId = flat.SocietyId }
            join cycle in db.BillingCycles.AsNoTracking()
                on new { invoice.CycleId, invoice.SocietyId }
                equals new { CycleId = cycle.Id, SocietyId = cycle.SocietyId }
            where invoice.SocietyId == societyId
            select new { invoice, flat, cycle };
        if (filter.CycleId is not null)
            query = query.Where(item => item.invoice.CycleId == filter.CycleId);
        if (filter.FlatId is not null)
            query = query.Where(item => item.invoice.FlatId == filter.FlatId);
        if (!string.IsNullOrWhiteSpace(filter.InvoiceGroup))
            query = query.Where(item => item.invoice.InvoiceGroup == filter.InvoiceGroup &&
                EF.Functions.DataLength(item.invoice.InvoiceGroup) == EF.Functions.DataLength(filter.InvoiceGroup));
        if (filter.IssueMonth is not null || filter.IssueYear is not null)
        {
            var (start, end) = workflows.InvoiceIssuePeriod(filter);
            query = query.Where(item =>
                item.invoice.IssueDate >= start && item.invoice.IssueDate < end);
        }
        else
        {
            query = query.Where(item => item.invoice.IssueDate >= filter.FromDate);
        }
        if (!string.IsNullOrWhiteSpace(filter.Status))
        {
            var status = workflows.ParseInvoiceStatus(filter.Status);
            query = query.Where(item => item.invoice.Status == status);
        }
        if (!privileged)
        {
            var residentId = await db.Residents.AsNoTracking()
                .Where(item => item.SocietyId == societyId && item.UserId == userId &&
                    item.Status == ResidentStatus.Active)
                .Select(item => item.Id).SingleOrDefaultAsync(cancellationToken);
            if (residentId == Guid.Empty)
                return new CollectionPage<InvoiceSummary>([], filter.Page, filter.PageSize, 0);
            query = query.Where(item => db.HouseholdAssignments.Any(assignment =>
                assignment.SocietyId == societyId &&
                assignment.FlatId == item.invoice.FlatId &&
                assignment.PersonProfileId == residentId &&
                assignment.EffectiveFrom <= item.invoice.IssueDate &&
                (assignment.EffectiveUntil == null ||
                    assignment.EffectiveUntil >= item.invoice.IssueDate)));
        }
        var total = await query.CountAsync(cancellationToken);
        var source = await query.OrderByDescending(item => item.invoice.IssueDate)
            .ThenBy(item => item.flat.Identifier).ThenBy(item => item.invoice.Id)
            .Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize)
            .ToListAsync(cancellationToken);
        var items = new List<InvoiceSummary>(source.Count);
        foreach (var item in source)
        {
            var penalty = await penalties.ProjectAsync(
                societyId, item.invoice.Id, IndiaToday(), cancellationToken);
            var originalOutstanding = await OriginalOutstandingAsync(
                societyId, item.invoice.Id, cancellationToken);
            items.Add(new InvoiceSummary(
                item.invoice.Id, item.invoice.FlatId, item.flat.Identifier, item.cycle.Id, item.cycle.Name,
                item.invoice.IssueDate, item.invoice.DueDate,
                workflows.DisplayStatus(
                    item.invoice.Status, originalOutstanding, penalty.Due),
                item.invoice.Total, originalOutstanding, penalty.Due,
                originalOutstanding + penalty.Due, item.invoice.Currency,
                item.invoice.InvoiceGroup, penalty));
        }
        return new CollectionPage<InvoiceSummary>(items, filter.Page, filter.PageSize, total);
    }

    public async Task<InvoiceGenerationResult> GenerateAsync(
        string actorId, string traceId, Guid societyId, Guid cycleId, string invoiceGroup,
        IReadOnlyList<Guid> flatIds,
        CancellationToken cancellationToken)
    {
        invoiceGroup = workflows.ValidateGeneration(invoiceGroup, flatIds);
        var requested = flatIds.Distinct().ToList();
        var cycle = await db.BillingCycles.SingleOrDefaultAsync(
            item => item.Id == cycleId && item.SocietyId == societyId, cancellationToken);
        if (cycle is null)
            throw new BillingValidationException("The billing cycle does not belong to this society.");
        var today = IndiaToday();
        var results = new List<InvoiceGenerationItem>();

        foreach (var flatId in requested.OrderBy(id => id))
        {
            await LockAsync(FinancialLockResource.Flat(flatId), cancellationToken);
            var flat = await db.Flats.SingleOrDefaultAsync(
                item => item.Id == flatId && item.SocietyId == societyId, cancellationToken);
            if (flat is null)
            {
                audit.Stage(AuditFailure(actorId, traceId, societyId, "Flat", flatId));
                results.Add(new InvoiceGenerationItem(flatId, null, "Failed", "Flat not found.", null));
                continue;
            }
            var existing = await db.Invoices.AsNoTracking().SingleOrDefaultAsync(item =>
                item.SocietyId == societyId && item.FlatId == flatId && item.CycleId == cycleId &&
                item.InvoiceGroup == invoiceGroup &&
                EF.Functions.DataLength(item.InvoiceGroup) == EF.Functions.DataLength(invoiceGroup),
                cancellationToken);
            if (existing is not null)
            {
                audit.Stage(new AuditEvent
                {
                    Id = Guid.NewGuid(), SocietyId = societyId, ActorId = actorId, Action = "IssueSkipped",
                    ResourceType = "Invoice", ResourceId = existing.Id, OccurredAt = clock.UtcNow,
                    Outcome = AuditOutcome.Allowed, TraceId = traceId
                });
                results.Add(new InvoiceGenerationItem(
                    flatId, flat.Identifier, "Skipped", "An invoice already exists.", existing.Id));
                continue;
            }

            var applicable = await ApplicableRulesAsync(
                societyId, flatId, cycle, invoiceGroup, cancellationToken);
            if (applicable.Count == 0)
            {
                audit.Stage(AuditFailure(actorId, traceId, societyId, "Flat", flatId));
                results.Add(new InvoiceGenerationItem(
                    flatId, flat.Identifier, "Failed", "No approved charge rules cover the cycle.", null));
                continue;
            }
            var societyName = await db.Societies.AsNoTracking()
                .Where(item => item.Id == societyId)
                .Select(item => item.Name)
                .SingleAsync(cancellationToken);
            var activeAssignment = await (
                from assignment in db.HouseholdAssignments.AsNoTracking()
                join resident in db.Residents.AsNoTracking()
                    on new { assignment.PersonProfileId, assignment.SocietyId }
                    equals new { PersonProfileId = resident.Id, resident.SocietyId }
                where assignment.SocietyId == societyId &&
                    assignment.FlatId == flatId &&
                    assignment.EffectiveFrom <= today &&
                    (assignment.EffectiveUntil == null ||
                        assignment.EffectiveUntil >= today)
                select new
                {
                    AssignmentId = assignment.Id,
                    ResidentId = resident.Id,
                    resident.FullName
                })
                .SingleOrDefaultAsync(cancellationToken);
            if (workflows.RequiresPrimaryResident(flat) &&
                activeAssignment is null)
            {
                audit.Stage(AuditFailure(actorId, traceId, societyId, "HouseholdAssignment", flatId));
                results.Add(new InvoiceGenerationItem(
                    flatId, flat.Identifier, "Failed",
                    "The occupied flat has no active primary resident.", null));
                continue;
            }
            var invoice = new Invoice
            {
                Id = Guid.NewGuid(), SocietyId = societyId, FlatId = flatId, CycleId = cycleId,
                IssueDate = today, DueDate = cycle.DueDate, Status = InvoiceStatus.Issued,
                Currency = "INR", InvoiceGroup = invoiceGroup,
                CreatedAt = clock.UtcNow, CreatedBy = actorId,
                RecipientType = workflows.RecipientType(flat),
                RecipientName = activeAssignment?.FullName ?? societyName,
                RecipientPersonProfileId = activeAssignment?.ResidentId,
                RecipientAssignmentId = activeAssignment?.AssignmentId,
                RecipientResolvedAt = clock.UtcNow
            };
            var lines = new List<InvoiceLine>();
            foreach (var rule in applicable)
            {
                var quantity = await QuantityAsync(rule, flat, cycle, societyId, cancellationToken);
                if (quantity <= 0)
                    continue;
                var (amount, tax) = workflows.CalculateLine(
                    quantity, rule.Rate, rule.TaxRate);
                var lineBasis = rule.QuantitySource == ChargeQuantitySource.FlatArea
                    ? ChargeBasis.Area
                    : ChargeBasis.Fixed;
                lines.Add(new InvoiceLine
                {
                    Id = Guid.NewGuid(), SocietyId = societyId, InvoiceId = invoice.Id,
                    RuleId = rule.Id, Category = rule.Category, RuleName = rule.Name,
                    LineCategory = InvoiceLineCategory.Original,
                    RuleVersion = rule.Version, Basis = lineBasis, Quantity = quantity,
                    UnitRate = rule.Rate, Amount = amount, TaxRate = rule.TaxRate,
                    TaxAmount = tax, CreatedAt = invoice.CreatedAt
                });
            }
            if (lines.Count == 0)
            {
                audit.Stage(AuditFailure(actorId, traceId, societyId, "Flat", flatId));
                results.Add(new InvoiceGenerationItem(
                    flatId, flat.Identifier, "Failed",
                    $"No applicable charge rules cover the {invoiceGroup} group for this flat.", null));
                continue;
            }
            invoice.Subtotal = lines.Sum(line => line.Amount);
            invoice.TaxTotal = lines.Sum(line => line.TaxAmount);
            invoice.Total = invoice.Subtotal + invoice.TaxTotal;
            db.Invoices.Add(invoice);
            db.InvoiceLines.AddRange(lines);
            await db.SaveChangesAsync(cancellationToken);
            await advanceAllocator.ApplyToInvoiceAsync(
                actorId, traceId, invoice.Id, societyId, flatId, cancellationToken);
            audit.Stage(new AuditEvent
            {
                Id = Guid.NewGuid(), SocietyId = societyId, ActorId = actorId, Action = "Issue",
                ResourceType = "Invoice", ResourceId = invoice.Id, OccurredAt = invoice.CreatedAt,
                Outcome = AuditOutcome.Succeeded, TraceId = traceId
            });
            results.Add(new InvoiceGenerationItem(
                flatId, flat.Identifier, "Created", null, invoice.Id));
        }

        return new InvoiceGenerationResult(
            results, results.Count(item => item.Status == "Created"),
            results.Count(item => item.Status == "Skipped"),
            results.Count(item => item.Status == "Failed"));
    }

    public async Task<byte[]?> GetInvoicePdfAsync(
        Guid societyId, Guid invoiceId, CancellationToken cancellationToken)
    {
        var detail = await GetInvoiceAsync(societyId, invoiceId, cancellationToken);
        if (detail is null)
            return null;
        var paymentRequest = await paymentRequests.EnsureCurrentAsync(
            societyId, detail, cancellationToken);
        return InvoicePdfSerializer.Serialize(detail, paymentRequest.Request);
    }

    private async Task<List<ChargeRule>> ApplicableRulesAsync(
        Guid societyId, Guid flatId, BillingCycle cycle, string invoiceGroup,
        CancellationToken cancellationToken)
    {
        var rules = await db.ChargeRules.AsNoTracking()
            .Where(item => item.SocietyId == societyId &&
                item.InvoiceGroup == invoiceGroup &&
                EF.Functions.DataLength(item.InvoiceGroup) == EF.Functions.DataLength(invoiceGroup) &&
                (item.FlatId == null || item.FlatId == flatId) &&
                item.EffectiveFrom <= cycle.StartDate &&
                (item.EffectiveUntil == null || item.EffectiveUntil >= cycle.EndDate))
            .ToListAsync(cancellationToken);
        var flat = await db.Flats.AsNoTracking().SingleAsync(
            item => item.Id == flatId && item.SocietyId == societyId, cancellationToken);
        var occupancies = await db.HouseholdAssignments.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.FlatId == flatId &&
                item.EffectiveFrom <= cycle.EndDate &&
                (item.EffectiveUntil == null || item.EffectiveUntil >= cycle.StartDate))
            .Select(item => item.Kind == AssignmentKind.Owner ? "Owner" : "Tenant")
            .ToListAsync(cancellationToken);

        return workflows.ApplicableRules(
            rules, flatId, flat, occupancies).ToList();
    }

    private async Task<decimal> QuantityAsync(
        ChargeRule rule, Flat flat, BillingCycle cycle, Guid societyId,
        CancellationToken cancellationToken) =>
        workflows.Quantity(
            rule,
            flat,
            rule.QuantitySource == ChargeQuantitySource.ResidentCount
                ? await ResidentCountAsync(
                    societyId, flat.Id, cycle, cancellationToken)
                : 0);

    private async Task<decimal> ResidentCountAsync(
        Guid societyId, Guid flatId, BillingCycle cycle, CancellationToken cancellationToken)
    {
        var assignment = await db.HouseholdAssignments.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.FlatId == flatId &&
                item.EffectiveFrom <= cycle.EndDate &&
                (item.EffectiveUntil == null || item.EffectiveUntil >= cycle.StartDate))
            .Select(item => item.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (assignment == Guid.Empty)
            return 0;
        var members = await db.FamilyMembers.AsNoTracking()
            .Where(item => item.SocietyId == societyId &&
                item.HouseholdAssignmentId == assignment &&
                item.EffectiveFrom <= cycle.EndDate &&
                (item.EffectiveUntil == null || item.EffectiveUntil >= cycle.StartDate))
            .CountAsync(cancellationToken);
        return 1 + members;
    }

    private async Task<decimal> OriginalOutstandingAsync(
        Guid societyId, Guid invoiceId, CancellationToken cancellationToken)
    {
        var original = await db.InvoiceLines.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.InvoiceId == invoiceId)
            .SumAsync(item => item.Amount + item.TaxAmount, cancellationToken);
        var allocations = await db.PaymentAllocations.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.InvoiceId == invoiceId)
            .SumAsync(item => item.Amount, cancellationToken);
        var reversals = await db.FinancialAdjustmentAllocations.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.InvoiceId == invoiceId)
            .SumAsync(item => item.Amount, cancellationToken);
        return decimal.Max(0, original - allocations - reversals);
    }

    private async Task StageAndSave(
        string actorId, string traceId, string action, string resourceType, Guid societyId,
        Guid resourceId, CancellationToken cancellationToken)
    {
        audit.Stage(new AuditEvent
        {
            Id = Guid.NewGuid(), SocietyId = societyId, ActorId = actorId, Action = action,
            ResourceType = resourceType, ResourceId = resourceId, OccurredAt = clock.UtcNow,
            Outcome = AuditOutcome.Succeeded, TraceId = traceId
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    private Task LockAsync(string key, CancellationToken cancellationToken) =>
        SqlServerFinancialLocks.AcquireAsync(db, key, cancellationToken);

    private CivilDate IndiaToday() => clock.IndiaToday();

    private AuditEvent AuditFailure(
        string actorId, string traceId, Guid societyId, string resourceType, Guid resourceId) => new()
        {
            Id = Guid.NewGuid(), SocietyId = societyId,
            ActorId = actorId, Action = "IssueFailed", ResourceType = resourceType,
            ResourceId = resourceId, OccurredAt = clock.UtcNow,
            Outcome = AuditOutcome.Failed, TraceId = traceId
        };

    private static ChargeRuleRecord Project(ChargeRule item) => new(
        item.Id, item.Name, item.Category, item.Basis.ToString(), item.Rate, item.TaxRate,
        item.EffectiveFrom, item.EffectiveUntil, item.FlatId, item.Version,
        item.InvoiceGroup, item.Applicability.ToString(), item.QuantitySource.ToString());

    private async Task<CollectionPage<T>> PageAsync<T>(
        IQueryable<T> query, int page, int pageSize, CancellationToken cancellationToken)
    {
        var offset = workflows.CheckedOffset(page, pageSize);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.Skip(offset).Take(pageSize).ToListAsync(cancellationToken);
        return new CollectionPage<T>(items, page, pageSize, total);
    }
}

public static class InvoicePdfSerializer
{
    public static byte[] Serialize(
        InvoiceDetail invoice, InvoicePaymentRequestRecord? paymentRequest = null)
    {
        var pdf = new SocietyDocumentPdf();
        DrawHeader(pdf, invoice);
        DrawInvoiceDetails(pdf, invoice);
        pdf.Advance(11);
        DrawChargeTableHeader(pdf);

        var number = 1;
        foreach (var line in invoice.Lines)
        {
            var description = string.IsNullOrWhiteSpace(line.RuleName) ||
                string.Equals(line.Category, line.RuleName, StringComparison.OrdinalIgnoreCase)
                ? line.Category : $"{line.Category} - {line.RuleName}";
            var descriptionLines = SocietyDocumentPdf.Wrap(
                description, ChargeColumnWidths[1] - 10, 9);
            var rowHeight = Math.Max(24, descriptionLines.Count * 11 + 8);
            if (pdf.WouldOverflow(rowHeight))
            {
                pdf.StartPage();
                DrawHeader(pdf, invoice, continued: true);
                DrawChargeTableHeader(pdf);
            }
            DrawChargeRow(pdf, number++, descriptionLines, line, rowHeight);
        }

        if (invoice.Lines.Count == 0)
        {
            if (pdf.WouldOverflow(24))
            {
                pdf.StartPage();
                DrawHeader(pdf, invoice, continued: true);
                DrawChargeTableHeader(pdf);
            }
            DrawEmptyChargeRow(pdf);
        }

        if (pdf.WouldOverflow(170))
        {
            pdf.StartPage();
            DrawHeader(pdf, invoice, continued: true);
        }
        pdf.Advance(11);
        DrawTotals(pdf, invoice);
        DrawAmountInWords(pdf, invoice);
        if (paymentRequest is not null)
            DrawPaymentQr(pdf, invoice, paymentRequest);
        DrawNotesArea(pdf, invoice);
        return pdf.Build();
    }

    private static void DrawHeader(
        SocietyDocumentPdf pdf, InvoiceDetail invoice, bool continued = false)
    {
        pdf.DrawSocietyHeader(
            invoice.SocietyName, invoice.SocietyAddress, "Maintenance Bill", continued);
    }

    private static void DrawInvoiceDetails(SocietyDocumentPdf pdf, InvoiceDetail invoice)
    {
        pdf.DrawDetailsRow(
        [
            ("Bill No.", invoice.Id.ToString("D")),
            ("Bill date", FormatDate(invoice.IssueDate))
        ], labelWidthRatio: 0.15f);
        pdf.DrawDetailsRow(
        [
            ("Member", invoice.OwnerNames.Count == 0 ? "-" : string.Join(", ", invoice.OwnerNames)),
            ("Flat No.", invoice.FlatIdentifier)
        ], labelWidthRatio: 0.15f);
        pdf.DrawDetailsRow(
        [
            ("Due date", FormatDate(invoice.DueDate)),
            ("Billing period", $"{FormatDate(invoice.PeriodStartDate)} - {FormatDate(invoice.PeriodEndDate)}")
        ], labelWidthRatio: 0.15f);
    }

    private static void DrawChargeTableHeader(SocietyDocumentPdf pdf)
    {
        var widths = ChargeColumnWidths;
        var labels = new[] { "Sr. No.", "Description", "Qty.", "Rate", "Amount", "Tax" };
        var top = pdf.Y;
        const float height = 24;
        pdf.DrawRect(SocietyDocumentPdf.Left, top, SocietyDocumentPdf.Width, height);
        DrawVerticals(pdf, widths, top, height);
        var x = SocietyDocumentPdf.Left;
        for (var index = 0; index < labels.Length; index++)
        {
            pdf.DrawText(labels[index], x + 4, top - 15, 9, true);
            x += widths[index];
        }
        pdf.Advance(height);
    }

    private static void DrawChargeRow(
        SocietyDocumentPdf pdf, int number, IReadOnlyList<string> descriptionLines,
        InvoiceLineRecord line, float height)
    {
        var widths = ChargeColumnWidths;
        var top = pdf.Y;
        pdf.DrawRect(SocietyDocumentPdf.Left, top, SocietyDocumentPdf.Width, height);
        DrawVerticals(pdf, widths, top, height);
        var baseline = top - 15;
        pdf.DrawText(number.ToString(CultureInfo.InvariantCulture), SocietyDocumentPdf.Left + 5, baseline);
        for (var index = 0; index < descriptionLines.Count; index++)
            pdf.DrawText(descriptionLines[index], SocietyDocumentPdf.Left + widths[0] + 5,
                baseline - index * 11);
        var x = SocietyDocumentPdf.Left + widths[0] + widths[1];
        pdf.DrawRightText($"{line.Quantity:0.####}", x + widths[2] - 5, baseline);
        x += widths[2];
        pdf.DrawRightText($"{line.UnitRate:0.##}", x + widths[3] - 5, baseline);
        x += widths[3];
        pdf.DrawRightText($"{line.Amount:0.##}", x + widths[4] - 5, baseline);
        x += widths[4];
        pdf.DrawRightText($"{line.TaxAmount:0.##}", x + widths[5] - 5, baseline);
        pdf.Advance(height);
    }

    private static void DrawEmptyChargeRow(SocietyDocumentPdf pdf)
    {
        const float height = 24;
        var top = pdf.Y;
        pdf.DrawRect(SocietyDocumentPdf.Left, top, SocietyDocumentPdf.Width, height);
        pdf.DrawText("No charge lines.", SocietyDocumentPdf.Left + 7, top - 15);
        pdf.Advance(height);
    }

    private static void DrawTotals(SocietyDocumentPdf pdf, InvoiceDetail invoice)
    {
        DrawTotalRow(pdf, "Subtotal", invoice.Subtotal, invoice.Currency);
        if (invoice.TaxTotal > 0)
            DrawTotalRow(pdf, "Tax", invoice.TaxTotal, invoice.Currency);
        DrawTotalRow(pdf, "Bill total", invoice.Total, invoice.Currency);
        DrawTotalRow(pdf, "Outstanding on bill charges", invoice.OriginalOutstanding, invoice.Currency);
        if (invoice.Penalty.Due > 0)
            DrawTotalRow(pdf, "Penalty due (including tax)", invoice.Penalty.Due, invoice.Currency);
        if (invoice.Penalty.MissedMonths > 0 || invoice.Penalty.Accrued > 0 ||
            invoice.Penalty.Settled > 0 || invoice.Penalty.Tax > 0)
        {
            DrawTotalsNote(pdf,
                $"Penalty: {invoice.Penalty.MissedMonths} missed month(s), accrued " +
                $"{invoice.Penalty.Accrued:0.##}, settled {invoice.Penalty.Settled:0.##}, " +
                $"tax {invoice.Penalty.Tax:0.##}, as of {FormatDate(invoice.Penalty.AsOfDate)}");
        }
        DrawTotalRow(pdf, "Total payable", invoice.TotalPayable, invoice.Currency, bold: true);
    }

    private static void DrawTotalRow(
        SocietyDocumentPdf pdf, string label, decimal amount, string currency, bool bold = false)
    {
        var top = pdf.Y;
        const float height = 21;
        var left = SocietyDocumentPdf.Left + SocietyDocumentPdf.Width - SocietyDocumentPdf.TotalsWidth;
        var amountColumn = left + SocietyDocumentPdf.TotalsLabelWidth;
        pdf.DrawRect(left, top, SocietyDocumentPdf.TotalsWidth, height);
        pdf.DrawLine(amountColumn, top, amountColumn, top - height);
        pdf.DrawText(label, left + 7, top - 14, 9, bold);
        pdf.DrawRightCurrencyText($"{amount:0.##}", currency,
            left + SocietyDocumentPdf.TotalsWidth - 7, top - 14, 9, bold);
        pdf.Advance(height);
    }

    private static void DrawTotalsNote(SocietyDocumentPdf pdf, string text)
    {
        var left = SocietyDocumentPdf.Left + SocietyDocumentPdf.Width - SocietyDocumentPdf.TotalsWidth;
        var lines = SocietyDocumentPdf.Wrap(text, SocietyDocumentPdf.TotalsWidth - 10, 9);
        var height = lines.Count * 12 + 8;
        var top = pdf.Y;
        pdf.DrawRect(left, top, SocietyDocumentPdf.TotalsWidth, height);
        var baseline = top - 15;
        foreach (var line in lines)
        {
            pdf.DrawText(line, left + 5, baseline, 9);
            baseline -= 12;
        }
        pdf.Advance(height);
    }

    private static void DrawAmountInWords(SocietyDocumentPdf pdf, InvoiceDetail invoice)
    {
        var lines = SocietyDocumentPdf.Wrap(invoice.AmountInWords, SocietyDocumentPdf.Width - 95, 9);
        var height = Math.Max(28, lines.Count * 12 + 12);
        if (pdf.WouldOverflow(height + 45))
        {
            pdf.StartPage();
            DrawHeader(pdf, invoice, continued: true);
        }
        var top = pdf.Y;
        pdf.DrawRect(SocietyDocumentPdf.Left, top, SocietyDocumentPdf.Width, height);
        pdf.DrawText("Amount in words:", SocietyDocumentPdf.Left + 6, top - 15, 9, true);
        var lineY = top - 15;
        foreach (var line in lines)
        {
            pdf.DrawText(line, SocietyDocumentPdf.Left + 92, lineY, 9);
            lineY -= 12;
        }
        pdf.Advance(height);
    }

    private static void DrawNotesArea(SocietyDocumentPdf pdf, InvoiceDetail invoice)
    {
        const float height = 44;
        if (pdf.WouldOverflow(height))
        {
            pdf.StartPage();
            DrawHeader(pdf, invoice, continued: true);
        }
        var top = pdf.Y;
        pdf.DrawRect(SocietyDocumentPdf.Left, top, SocietyDocumentPdf.Width, height);
        pdf.DrawText("Notes", SocietyDocumentPdf.Left + 6, top - 15, 9, true);
    }

    private static void DrawPaymentQr(
        SocietyDocumentPdf pdf, InvoiceDetail invoice, InvoicePaymentRequestRecord request)
    {
        const float qrSize = 132;
        const float labelHeight = 48;
        var requiredHeight = qrSize + labelHeight + 8;
        if (pdf.WouldOverflow(requiredHeight + 44))
        {
            pdf.StartPage();
            DrawHeader(pdf, invoice, continued: true);
        }

        var top = pdf.Y;
        pdf.DrawText("Pay this invoice with UPI", SocietyDocumentPdf.Left, top - 12, 9, true);
        pdf.DrawText($"Amount: INR {request.Amount}", SocietyDocumentPdf.Left, top - 26);
        pdf.DrawText($"Reference: {request.Reference}", SocietyDocumentPdf.Left, top - 40);
        pdf.DrawQrCode(
            request.UpiUri, SocietyDocumentPdf.Left, top - labelHeight, qrSize);
        pdf.Advance(requiredHeight);
    }

    private static void DrawVerticals(
        SocietyDocumentPdf pdf, IReadOnlyList<float> widths, float top, float height)
    {
        var x = SocietyDocumentPdf.Left;
        foreach (var width in widths.Take(widths.Count - 1))
        {
            x += width;
            pdf.DrawLine(x, top, x, top - height);
        }
    }

    private static string FormatDate(CivilDate date) =>
        date.ToString("dd MMM yyyy", CultureInfo.InvariantCulture);

    private static readonly float[] ChargeColumnWidths = [87.17f, 87.17f, 87.17f, 87.17f, 87.17f, 87.15f];

    private static void Write(Stream stream, string value) =>
        stream.Write(Encoding.ASCII.GetBytes(value));
}

