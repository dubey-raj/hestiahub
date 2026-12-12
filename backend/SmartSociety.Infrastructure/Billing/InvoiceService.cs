using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SmartSociety.Application.Auditing;
using SmartSociety.Application.Billing;
using SmartSociety.Domain.Auditing;
using SmartSociety.Domain.Billing;
using SmartSociety.Domain.Residents;
using SmartSociety.Domain.Notifications;
using SmartSociety.Domain.Societies;
using SmartSociety.Application.Payments;
using SmartSociety.Infrastructure.Documents;
using SmartSociety.Infrastructure.Persistence;

namespace SmartSociety.Infrastructure.Billing;

public sealed class InvoiceService(
    SocietyDbContext db, IAuditWriter audit, IAdvanceAllocator advanceAllocator,
    IPenaltyCalculator penalties, IInvoicePaymentRequestService paymentRequests,
    TimeProvider timeProvider)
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
        ValidateText(request.Name, 100, "Name");
        ValidateText(request.Category, 100, "Category");
        ValidateText(request.InvoiceGroup, 100, "Invoice group");
        if (!Enum.TryParse<ChargeBasis>(request.Basis, true, out var basis) || !Enum.IsDefined(basis))
            throw new BillingValidationException("Basis must be Fixed or Area.");
        if (!Enum.TryParse<ChargeApplicability>(request.Applicability, true, out var applicability) ||
            !Enum.IsDefined(applicability))
            throw new BillingValidationException("The charge applicability is invalid.");
        if (!Enum.TryParse<ChargeQuantitySource>(request.QuantitySource, true, out var quantitySource) ||
            !Enum.IsDefined(quantitySource))
            throw new BillingValidationException("The quantity source is invalid.");
        if (request.Rate < 0 || decimal.Round(request.Rate, 4) != request.Rate)
            throw new BillingValidationException("Rate must be a non-negative value with at most 4 decimals.");
        if (request.TaxRate is < 0 or > 100 || decimal.Round(request.TaxRate, 4) != request.TaxRate)
            throw new BillingValidationException("Tax rate must be between 0 and 100 with at most 4 decimals.");
        if (request.EffectiveUntil is not null && request.EffectiveUntil < request.EffectiveFrom)
            throw new BillingValidationException("Effective until cannot precede effective from.");

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await LockAsync($"charge-rules:{societyId:D}", cancellationToken);
        if (request.FlatId is not null && !await db.Flats.AnyAsync(
                item => item.Id == request.FlatId && item.SocietyId == societyId, cancellationToken))
            throw new BillingValidationException("The flat does not belong to this society.");
        if (await db.ChargeRules.AnyAsync(item =>
                item.SocietyId == societyId && item.Category == request.Category.Trim() &&
                item.FlatId == request.FlatId && item.EffectiveFrom <= (request.EffectiveUntil ?? DateOnly.MaxValue) &&
                (item.EffectiveUntil ?? DateOnly.MaxValue) >= request.EffectiveFrom, cancellationToken))
            throw new BillingValidationException("An overlapping effective rule exists for this category.");

        var item = new ChargeRule
        {
            Id = Guid.NewGuid(), SocietyId = societyId, FlatId = request.FlatId,
            Name = request.Name.Trim(), Category = request.Category.Trim(), Basis = basis,
            Rate = request.Rate, TaxRate = request.TaxRate, EffectiveFrom = request.EffectiveFrom,
            EffectiveUntil = request.EffectiveUntil, Version = 1,
            InvoiceGroup = request.InvoiceGroup.Trim(), Applicability = applicability,
            QuantitySource = quantitySource,
            CreatedAt = timeProvider.GetUtcNow(), CreatedBy = actorId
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
        ValidateText(request.Name, 100, "Name");
        if (request.EndDate < request.StartDate)
            throw new BillingValidationException("Cycle end date cannot precede its start date.");
        if (request.DueDate < request.EndDate)
            throw new BillingValidationException("Cycle due date cannot precede its end date.");

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await LockAsync($"billing-cycles:{societyId:D}", cancellationToken);
        if (await db.BillingCycles.AnyAsync(item =>
                item.SocietyId == societyId &&
                (item.Name == request.Name.Trim() ||
                 item.StartDate <= request.EndDate && item.EndDate >= request.StartDate), cancellationToken))
            throw new BillingValidationException("The billing cycle name or period is already in use.");

        var item = new BillingCycle
        {
            Id = Guid.NewGuid(), SocietyId = societyId, Name = request.Name.Trim(),
            StartDate = request.StartDate, EndDate = request.EndDate, DueDate = request.DueDate,
            CreatedAt = timeProvider.GetUtcNow(), CreatedBy = actorId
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
        var ownerNames = await (
            from ownership in db.Ownerships.AsNoTracking()
            join resident in db.Residents.AsNoTracking()
                on new { ownership.ResidentId, ownership.SocietyId }
                equals new { ResidentId = resident.Id, resident.SocietyId }
            where ownership.SocietyId == societyId && ownership.FlatId == invoice.FlatId &&
                ownership.EffectiveFrom <= invoice.IssueDate &&
                (ownership.EffectiveUntil == null || ownership.EffectiveUntil >= invoice.IssueDate)
            orderby resident.FullName
            select resident.FullName).ToListAsync(cancellationToken);
        if (ownerNames.Count == 0)
        {
            var today = IndiaToday();
            ownerNames = await (
                from ownership in db.Ownerships.AsNoTracking()
                join resident in db.Residents.AsNoTracking()
                    on new { ownership.ResidentId, ownership.SocietyId }
                    equals new { ResidentId = resident.Id, resident.SocietyId }
                where ownership.SocietyId == societyId && ownership.FlatId == invoice.FlatId &&
                    ownership.EffectiveFrom <= today &&
                    (ownership.EffectiveUntil == null || ownership.EffectiveUntil >= today) &&
                    resident.Status == ResidentStatus.Active
                orderby resident.FullName
                select resident.FullName).ToListAsync(cancellationToken);
        }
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
        var displayStatus = DisplayStatus(invoice.Status, originalOutstanding, penalty.Due);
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
        ValidatePage(filter.Page, filter.PageSize);
        var privileged = roles.Contains(SocietyRoleNames.SocietyAdministrator) ||
            roles.Contains(SocietyRoleNames.Treasurer);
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
            query = query.Where(item => item.invoice.InvoiceGroup == filter.InvoiceGroup);
        if (filter.IssueMonth is not null || filter.IssueYear is not null)
        {
            var year = filter.IssueYear ?? filter.FromDate.Year;
            var month = filter.IssueMonth ?? 1;
            if (month is < 1 or > 12)
                throw new BillingValidationException("The invoice month filter is invalid.");
            var start = new DateOnly(year, month, 1);
            var end = start.AddMonths(1);
            query = query.Where(item =>
                item.invoice.IssueDate >= start && item.invoice.IssueDate < end);
        }
        else
        {
            query = query.Where(item => item.invoice.IssueDate >= filter.FromDate);
        }
        if (!string.IsNullOrWhiteSpace(filter.Status))
        {
            if (!Enum.TryParse<InvoiceStatus>(filter.Status, true, out var status) || !Enum.IsDefined(status))
                throw new BillingValidationException("The invoice status filter is invalid.");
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
            query = query.Where(item => db.Ownerships.Any(ownership =>
                ownership.SocietyId == societyId && ownership.FlatId == item.invoice.FlatId &&
                ownership.ResidentId == residentId && ownership.EffectiveFrom <= item.invoice.IssueDate &&
                (ownership.EffectiveUntil == null || ownership.EffectiveUntil >= item.invoice.IssueDate)));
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
                DisplayStatus(item.invoice.Status, originalOutstanding, penalty.Due),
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
        ValidateText(invoiceGroup, 100, "Invoice group");
        if (flatIds.Count is 0 or > 100 || flatIds.Contains(Guid.Empty))
            throw new BillingValidationException("Provide between 1 and 100 flat identifiers.");
        invoiceGroup = invoiceGroup.Trim();
        var requested = flatIds.Distinct().ToList();
        var cycle = await db.BillingCycles.SingleOrDefaultAsync(
            item => item.Id == cycleId && item.SocietyId == societyId, cancellationToken);
        if (cycle is null)
            throw new BillingValidationException("The billing cycle does not belong to this society.");
        var today = IndiaToday();
        var results = new List<InvoiceGenerationItem>();

        foreach (var flatId in requested.OrderBy(id => id))
        {
            await LockAsync($"financial-flat:{flatId:D}", cancellationToken);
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
                item.InvoiceGroup == invoiceGroup,
                cancellationToken);
            if (existing is not null)
            {
                audit.Stage(new AuditEvent
                {
                    Id = Guid.NewGuid(), SocietyId = societyId, ActorId = actorId, Action = "IssueSkipped",
                    ResourceType = "Invoice", ResourceId = existing.Id, OccurredAt = timeProvider.GetUtcNow(),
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
            var invoice = new Invoice
            {
                Id = Guid.NewGuid(), SocietyId = societyId, FlatId = flatId, CycleId = cycleId,
                IssueDate = today, DueDate = cycle.DueDate, Status = InvoiceStatus.Issued,
                Currency = "INR", InvoiceGroup = invoiceGroup,
                CreatedAt = timeProvider.GetUtcNow(), CreatedBy = actorId
            };
            var lines = new List<InvoiceLine>();
            foreach (var rule in applicable)
            {
                var quantity = await QuantityAsync(rule, flat, cycle, societyId, cancellationToken);
                if (quantity <= 0)
                    continue;
                var amount = RoundCurrency(quantity * rule.Rate);
                var tax = RoundCurrency(amount * rule.TaxRate / 100m);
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
                (item.FlatId == null || item.FlatId == flatId) &&
                item.EffectiveFrom <= cycle.StartDate &&
                (item.EffectiveUntil == null || item.EffectiveUntil >= cycle.EndDate))
            .ToListAsync(cancellationToken);
        var specificCategories = rules.Where(item => item.FlatId == flatId)
            .Select(item => item.Category).ToHashSet(StringComparer.Ordinal);
        rules = rules.Where(item => item.FlatId == flatId ||
            !specificCategories.Contains(item.Category)).ToList();

        var flat = await db.Flats.AsNoTracking().SingleAsync(
            item => item.Id == flatId && item.SocietyId == societyId, cancellationToken);
        var occupancies = await db.Occupancies.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.FlatId == flatId &&
                item.MoveInDate <= cycle.EndDate &&
                (item.MoveOutDate == null || item.MoveOutDate >= cycle.StartDate))
            .Select(item => item.OccupantType)
            .ToListAsync(cancellationToken);

        return rules.Where(rule =>
            rule.Applicability == ChargeApplicability.All ||
            rule.Applicability == ChargeApplicability.OwnerOccupied &&
                occupancies.Any(type => type.Equals("Owner", StringComparison.OrdinalIgnoreCase)) ||
            rule.Applicability == ChargeApplicability.TenantOccupied &&
                occupancies.Any(type => type.Equals("Tenant", StringComparison.OrdinalIgnoreCase)) ||
            rule.Applicability == ChargeApplicability.Vacant &&
                flat.OccupancyStatus == FlatOccupancyStatus.Vacant &&
                occupancies.Count == 0 ||
            rule.Applicability == ChargeApplicability.SharedParking &&
                flat.UsesSharedParking
        ).ToList();
    }

    private async Task<decimal> QuantityAsync(
        ChargeRule rule, Flat flat, BillingCycle cycle, Guid societyId,
        CancellationToken cancellationToken) =>
        rule.QuantitySource switch
        {
            ChargeQuantitySource.Fixed => 1m,
            ChargeQuantitySource.FlatArea => flat.Area,
            ChargeQuantitySource.ParkingAllocation => flat.ParkingCount,
            ChargeQuantitySource.ResidentCount => await ResidentCountAsync(
                societyId, flat.Id, cycle, cancellationToken),
            _ => rule.Basis == ChargeBasis.Fixed ? 1m : flat.Area
        };

    private async Task<decimal> ResidentCountAsync(
        Guid societyId, Guid flatId, BillingCycle cycle, CancellationToken cancellationToken)
    {
        var occupancyResidents = await db.Occupancies.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.FlatId == flatId &&
                item.MoveInDate <= cycle.EndDate &&
                (item.MoveOutDate == null || item.MoveOutDate >= cycle.StartDate))
            .Select(item => item.ResidentId)
            .ToListAsync(cancellationToken);
        var ownershipResidents = await db.Ownerships.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.FlatId == flatId &&
                item.EffectiveFrom <= cycle.EndDate &&
                (item.EffectiveUntil == null || item.EffectiveUntil >= cycle.StartDate))
            .Select(item => item.ResidentId)
            .ToListAsync(cancellationToken);
        return occupancyResidents.Concat(ownershipResidents).Distinct().Count();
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
            ResourceType = resourceType, ResourceId = resourceId, OccurredAt = timeProvider.GetUtcNow(),
            Outcome = AuditOutcome.Succeeded, TraceId = traceId
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task LockAsync(string key, CancellationToken cancellationToken) =>
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellationToken);

    private DateOnly IndiaToday() =>
        DateOnly.FromDateTime(timeProvider.GetUtcNow().ToOffset(TimeSpan.FromHours(5.5)).DateTime);

    private AuditEvent AuditFailure(
        string actorId, string traceId, Guid societyId, string resourceType, Guid resourceId) => new()
        {
            Id = Guid.NewGuid(), SocietyId = societyId,
            ActorId = actorId, Action = "IssueFailed", ResourceType = resourceType,
            ResourceId = resourceId, OccurredAt = timeProvider.GetUtcNow(),
            Outcome = AuditOutcome.Failed, TraceId = traceId
        };

    private static ChargeRuleRecord Project(ChargeRule item) => new(
        item.Id, item.Name, item.Category, item.Basis.ToString(), item.Rate, item.TaxRate,
        item.EffectiveFrom, item.EffectiveUntil, item.FlatId, item.Version,
        item.InvoiceGroup, item.Applicability.ToString(), item.QuantitySource.ToString());

    private static decimal RoundCurrency(decimal value) =>
        decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    private static string DisplayStatus(
        InvoiceStatus stored, decimal originalOutstanding, decimal penaltyDue)
    {
        if (stored == InvoiceStatus.Cancelled)
            return stored.ToString();
        return originalOutstanding <= 0 && penaltyDue <= 0
            ? InvoiceStatus.Paid.ToString()
            : originalOutstanding <= 0 || stored == InvoiceStatus.PartiallyPaid
                ? InvoiceStatus.PartiallyPaid.ToString()
                : InvoiceStatus.Issued.ToString();
    }

    private static async Task<CollectionPage<T>> PageAsync<T>(
        IQueryable<T> query, int page, int pageSize, CancellationToken cancellationToken)
    {
        ValidatePage(page, pageSize);
        var offset = ((long)page - 1) * pageSize;
        if (offset > int.MaxValue)
            throw new BillingValidationException("The requested page is too large.");
        var total = await query.CountAsync(cancellationToken);
        var items = await query.Skip((int)offset).Take(pageSize).ToListAsync(cancellationToken);
        return new CollectionPage<T>(items, page, pageSize, total);
    }

    private static void ValidatePage(int page, int pageSize)
    {
        if (page < 1 || pageSize is < 1 or > 100)
            throw new BillingValidationException("Invalid pagination.");
    }

    private static void ValidateText(string value, int maximum, string name)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Trim().Length > maximum)
            throw new BillingValidationException($"{name} is invalid.");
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

    private static string FormatDate(DateOnly date) =>
        date.ToString("dd MMM yyyy", CultureInfo.InvariantCulture);

    private static readonly float[] ChargeColumnWidths = [87.17f, 87.17f, 87.17f, 87.17f, 87.17f, 87.15f];

    private static void Write(Stream stream, string value) =>
        stream.Write(Encoding.ASCII.GetBytes(value));
}
