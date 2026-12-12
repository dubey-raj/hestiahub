using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SmartSociety.Application.Auditing;
using SmartSociety.Application.Payments;
using SmartSociety.Application.Billing;
using SmartSociety.Domain.Auditing;
using SmartSociety.Domain.Billing;
using SmartSociety.Domain.Payments;
using SmartSociety.Domain.Residents;
using SmartSociety.Domain.Societies;
using SmartSociety.Infrastructure.Documents;
using SmartSociety.Infrastructure.Persistence;

namespace SmartSociety.Infrastructure.Payments;

public sealed class PaymentService(
    SocietyDbContext db, IAuditWriter audit, IPenaltyCalculator penalties,
    IInvoicePaymentRequestService paymentRequests, TimeProvider timeProvider)
    : IPaymentService, IAdvanceAllocator
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<PaymentRecord> RecordAsync(
        string actorId, string traceId, Guid societyId, CreatePayment request,
        CancellationToken cancellationToken)
    {
        ValidatePayment(request);
        await LockFlatAsync(request.FlatId, cancellationToken);
        var created = await CreatePaymentAsync(actorId, traceId, societyId, request, cancellationToken);
        audit.Stage(new AuditEvent
        {
            Id = Guid.NewGuid(), SocietyId = societyId, ActorId = actorId, Action = "Record",
            ResourceType = "Payment", ResourceId = created.Id, OccurredAt = timeProvider.GetUtcNow(),
            Outcome = AuditOutcome.Succeeded, TraceId = traceId
        });
        await db.SaveChangesAsync(cancellationToken);
        var result = await ToRecordAsync(created.Id, societyId, cancellationToken);
        return result;
    }

    public async Task<UpiPaymentReconciliationRecord?> ReconcileUpiAsync(
        string actorId, string traceId, Guid societyId,
        CreateUpiPaymentReconciliation request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.RequestReference) ||
            request.RequestReference.Trim().Length > 35)
            throw new PaymentValidationException("The UPI payment reference is invalid.");
        if (string.IsNullOrWhiteSpace(request.BankTransactionId) ||
            request.BankTransactionId.Trim().Length > 200)
            throw new PaymentValidationException("The bank transaction ID is invalid.");

        var paymentRequest = await paymentRequests.GetByReferenceAsync(
            societyId, request.RequestReference.Trim(), cancellationToken);
        if (paymentRequest is null)
            return null;

        await LockFlatAsync(paymentRequest.FlatId, cancellationToken);
        paymentRequest = await paymentRequests.GetByReferenceAsync(
            societyId, request.RequestReference.Trim(), cancellationToken);
        if (paymentRequest is null)
            return null;

        var payment = new CreatePayment(
            paymentRequest.FlatId, request.Amount, request.StatementDate, "UPI",
            paymentRequest.Reference, request.BankTransactionId.Trim());
        ValidatePayment(payment);
        var created = await CreatePaymentAsync(
            actorId, traceId, societyId, payment, cancellationToken, paymentRequest.InvoiceId);
        await db.SaveChangesAsync(cancellationToken);
        await ApplyAvailableAdvanceAsync(
            societyId, paymentRequest.FlatId, actorId, null, cancellationToken);
        var currentRequest = await db.InvoicePaymentRequests.SingleOrDefaultAsync(item =>
            item.SocietyId == societyId && item.InvoiceId == paymentRequest.InvoiceId &&
            item.IsCurrent, cancellationToken);
        if (currentRequest is not null)
        {
            currentRequest.IsCurrent = false;
            currentRequest.SupersededAt = timeProvider.GetUtcNow();
        }
        await db.SaveChangesAsync(cancellationToken);
        audit.Stage(new AuditEvent
        {
            Id = Guid.NewGuid(), SocietyId = societyId, ActorId = actorId,
            Action = "ReconcileUPI", ResourceType = "Payment", ResourceId = created.Id,
            OccurredAt = timeProvider.GetUtcNow(), Outcome = AuditOutcome.Succeeded,
            TraceId = traceId
        });
        await db.SaveChangesAsync(cancellationToken);

        var record = await ToRecordAsync(created.Id, societyId, cancellationToken);
        var invoiceOutstanding = await InvoiceOutstandingAsync(
            societyId, paymentRequest.InvoiceId, IndiaToday(), cancellationToken);
        return new UpiPaymentReconciliationRecord(
            created.Id, paymentRequest.InvoiceId, paymentRequest.Reference,
            payment.ExternalReference!, Money(request.Amount), Money(invoiceOutstanding),
            record.Advance, actorId);
    }

    public async Task<PaymentPage> ListAsync(
        string userId, IReadOnlyList<string> roles, Guid societyId, int page, int pageSize,
        CancellationToken cancellationToken)
    {
        ValidatePage(page, pageSize);
        var privileged = roles.Contains(SocietyRoleNames.SocietyAdministrator) ||
            roles.Contains(SocietyRoleNames.Treasurer);
        var query =
            from payment in db.Payments.AsNoTracking()
            join flat in db.Flats.AsNoTracking()
                on new { payment.FlatId, payment.SocietyId }
                equals new { FlatId = flat.Id, SocietyId = flat.SocietyId }
            where payment.SocietyId == societyId
            select new { payment, flat };
        if (!privileged)
        {
            var residentId = await db.Residents.AsNoTracking()
                .Where(item => item.SocietyId == societyId && item.UserId == userId &&
                    item.Status == ResidentStatus.Active)
                .Select(item => item.Id).SingleOrDefaultAsync(cancellationToken);
            if (residentId == Guid.Empty)
                return new PaymentPage([], page, pageSize, 0);
            query = query.Where(item => db.Ownerships.Any(ownership =>
                ownership.SocietyId == societyId && ownership.FlatId == item.payment.FlatId &&
                ownership.ResidentId == residentId &&
                ownership.EffectiveFrom <= item.payment.PaymentDate &&
                (ownership.EffectiveUntil == null ||
                    ownership.EffectiveUntil >= item.payment.PaymentDate)));
        }
        var total = await query.CountAsync(cancellationToken);
        var source = await query.OrderByDescending(item => item.payment.PaymentDate)
            .ThenByDescending(item => item.payment.CreatedAt).ThenBy(item => item.payment.Id)
            .Skip(((long)page - 1 > int.MaxValue ? throw new PaymentValidationException(
                "The requested page is too large.") : (page - 1) * pageSize))
            .Take(pageSize).Select(item => new
            {
                item.payment.Id, item.payment.FlatId, FlatIdentifier = item.flat.Identifier,
                item.payment.Mode, item.payment.PayerReference, item.payment.ExternalReference
            }).ToListAsync(cancellationToken);
        var items = new List<PaymentHistoryRecord>(source.Count);
        foreach (var item in source)
        {
            var record = await ToRecordAsync(item.Id, societyId, cancellationToken);
            items.Add(new PaymentHistoryRecord(
                record.Id, record.FlatId, item.FlatIdentifier, record.Date, record.Amount,
                record.Advance, item.Mode, item.PayerReference, item.ExternalReference,
                record.PenaltySettled, record.Allocations, record.ResultingBalance, record.Currency));
        }
        return new PaymentPage(items, page, pageSize, total);
    }

    public async Task<FlatBalanceRecord?> GetBalanceAsync(
        Guid societyId, Guid flatId, CancellationToken cancellationToken)
    {
        var flat = await db.Flats.AsNoTracking()
            .Where(item => item.Id == flatId && item.SocietyId == societyId)
            .Select(item => item.Identifier).SingleOrDefaultAsync(cancellationToken);
        if (flat is null)
            return null;
        var originalOutstanding = await OriginalOutstandingForFlatAsync(
            societyId, flatId, cancellationToken);
        var penalty = await PenaltyDueForFlatAsync(
            societyId, flatId, IndiaToday(), cancellationToken);
        var outstanding = originalOutstanding + penalty.Due;
        var advance = await db.AdvanceBalances.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.FlatId == flatId)
            .Select(item => item.Amount).SingleOrDefaultAsync(cancellationToken);
        return new FlatBalanceRecord(
            flatId, flat, Money(originalOutstanding), Money(penalty.Due), Money(penalty.Tax),
            Money(outstanding), Money(advance));
    }

    public async Task<byte[]?> GetReceiptAsync(
        Guid societyId, Guid paymentId, CancellationToken cancellationToken)
    {
        var detail = await GetReceiptDetailAsync(societyId, paymentId, cancellationToken);
        return detail is null ? null : ReceiptPdfSerializer.Serialize(detail);
    }

    public async Task<PaymentReceiptDetail?> GetReceiptDetailAsync(
        Guid societyId, Guid paymentId, CancellationToken cancellationToken)
    {
        var payment = await db.Payments.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == paymentId && item.SocietyId == societyId,
                cancellationToken);
        if (payment is null)
            return null;
        var record = await ToRecordAsync(paymentId, societyId, cancellationToken);
        return await BuildReceiptDetailAsync(payment, record, societyId, cancellationToken);
    }

    private async Task<PaymentReceiptDetail> BuildReceiptDetailAsync(
        Payment payment, PaymentRecord record, Guid societyId,
        CancellationToken cancellationToken)
    {
        var flatIdentifier = await db.Flats.AsNoTracking()
            .Where(item => item.Id == payment.FlatId && item.SocietyId == societyId)
            .Select(item => item.Identifier).SingleAsync(cancellationToken);
        var society = await db.Societies.AsNoTracking().Where(item => item.Id == societyId)
            .Select(item => new { item.Name, item.Address }).SingleAsync(cancellationToken);
        var ownerNames = await (
            from ownership in db.Ownerships.AsNoTracking()
            join resident in db.Residents.AsNoTracking()
                on new { ownership.ResidentId, ownership.SocietyId }
                equals new { ResidentId = resident.Id, resident.SocietyId }
            where ownership.SocietyId == societyId && ownership.FlatId == payment.FlatId &&
                ownership.EffectiveFrom <= payment.PaymentDate &&
                (ownership.EffectiveUntil == null || ownership.EffectiveUntil >= payment.PaymentDate)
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
                where ownership.SocietyId == societyId && ownership.FlatId == payment.FlatId &&
                    ownership.EffectiveFrom <= today &&
                    (ownership.EffectiveUntil == null || ownership.EffectiveUntil >= today) &&
                    resident.Status == ResidentStatus.Active
                orderby resident.FullName
                select resident.FullName).ToListAsync(cancellationToken);
        }
        var penaltySettlements = await db.PenaltySettlements.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.PaymentId == payment.Id &&
                item.ReversedAt == null)
            .GroupBy(item => item.InvoiceId)
            .Select(group => new
            {
                InvoiceId = group.Key,
                Amount = group.Sum(item => item.Amount + item.TaxAmount)
            }).ToListAsync(cancellationToken);
        var penaltiesByInvoice = penaltySettlements.ToDictionary(item => item.InvoiceId, item => item.Amount);
        var allocationsByInvoice = record.Allocations.ToDictionary(
            item => item.InvoiceId, item => item.Amount);
        var invoiceIds = allocationsByInvoice.Keys.Concat(penaltiesByInvoice.Keys)
            .Distinct().OrderBy(id => id).ToList();
        var billingPeriods = await (
            from invoice in db.Invoices.AsNoTracking()
            join cycle in db.BillingCycles.AsNoTracking()
                on new { invoice.CycleId, invoice.SocietyId }
                equals new { CycleId = cycle.Id, cycle.SocietyId }
            where invoice.SocietyId == societyId && invoiceIds.Contains(invoice.Id)
            select new { invoice.Id, cycle.StartDate })
            .ToDictionaryAsync(item => item.Id, item => item.StartDate, cancellationToken);
        var allocations = invoiceIds.Select(invoiceId =>
        {
            var billingPeriod = billingPeriods[invoiceId]
                .ToString("MMMM-yyyy", CultureInfo.InvariantCulture);
            return new PaymentReceiptAllocationRecord(
                invoiceId,
                $"{billingPeriod} : {invoiceId:D}",
                allocationsByInvoice.GetValueOrDefault(invoiceId, "0.00"),
                Money(penaltiesByInvoice.GetValueOrDefault(invoiceId)));
        }).ToList();
        return new PaymentReceiptDetail(
            payment.Id, payment.FlatId, society.Name, society.Address, flatIdentifier, ownerNames,
            record.Date, record.Amount,
            SocietyDocumentPdf.AmountInWords(payment.Amount, payment.Currency),
            payment.Mode.ToString(), payment.PayerReference, payment.ExternalReference,
            record.Advance, record.PenaltySettled, record.ResultingBalance, allocations,
            payment.Currency);
    }

    public async Task<FinancialAdjustmentRecord> AdjustAsync(
        string actorId, string traceId, Guid societyId, CreateFinancialAdjustment request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length > 1000)
            throw new PaymentValidationException("A reason of at most 1000 characters is required.");
        var payment = await db.Payments.SingleOrDefaultAsync(item =>
            item.Id == request.OriginalPaymentId && item.SocietyId == societyId, cancellationToken);
        if (payment is null)
            throw new PaymentValidationException("The original payment does not belong to this society.");
        if (payment.Status != PaymentStatus.Recorded)
            throw new PaymentValidationException("The payment has already been corrected.");
        ValidateReplacement(request.Replacement, payment.FlatId);
        await LockFlatAsync(payment.FlatId, cancellationToken);
        if (await db.FinancialAdjustments.AnyAsync(item =>
                item.SocietyId == societyId && item.OriginalPaymentId == payment.Id, cancellationToken))
            throw new PaymentValidationException("The payment has already been corrected.");

        var originalSnapshot = await SnapshotAsync(payment.Id, societyId, cancellationToken);
        var originalAllocations = await db.PaymentAllocations
            .Where(item => item.SocietyId == societyId && item.PaymentId == payment.Id)
            .ToListAsync(cancellationToken);
        var adjustment = new FinancialAdjustment
        {
            Id = Guid.NewGuid(), SocietyId = societyId, FlatId = payment.FlatId,
            OriginalPaymentId = payment.Id, Reason = request.Reason.Trim(),
            OriginalSnapshot = JsonSerializer.Serialize(originalSnapshot, JsonOptions),
            CorrectionSnapshot = JsonSerializer.Serialize<object?>(null, JsonOptions),
            CreatedAt = timeProvider.GetUtcNow(), CreatedBy = actorId
        };
        db.FinancialAdjustments.Add(adjustment);
        db.FinancialAdjustmentAllocations.AddRange(originalAllocations.Select(allocation =>
            new FinancialAdjustmentAllocation
            {
                Id = Guid.NewGuid(), SocietyId = societyId,
                FinancialAdjustmentId = adjustment.Id,
                OriginalAllocationId = allocation.Id, InvoiceId = allocation.InvoiceId,
                InvoiceLineId = allocation.InvoiceLineId, LineAmount = -allocation.LineAmount,
                TaxAmount = -allocation.TaxAmount, Amount = -allocation.Amount,
                CreatedAt = adjustment.CreatedAt
            }));

        var advance = await GetOrCreateAdvanceAsync(societyId, payment.FlatId, cancellationToken);
        var remainingAdvance = await db.AdvanceMovements
            .Where(item => item.SocietyId == societyId && item.SourcePaymentId == payment.Id)
            .SumAsync(item => item.Amount, cancellationToken);
        if (remainingAdvance > 0)
        {
            advance.Amount -= remainingAdvance;
            advance.UpdatedAt = adjustment.CreatedAt;
            db.AdvanceMovements.Add(new AdvanceMovement
            {
                Id = Guid.NewGuid(), SocietyId = societyId, FlatId = payment.FlatId,
                SourcePaymentId = payment.Id, Kind = AdvanceMovementKind.Reversal,
                Amount = -remainingAdvance, RunningBalance = advance.Amount,
                CreatedAt = adjustment.CreatedAt, CreatedBy = actorId
            });
        }
        payment.Status = PaymentStatus.Reversed;
        payment.ReversedAt = adjustment.CreatedAt;
        await db.SaveChangesAsync(cancellationToken);
        await penalties.ReverseSettlementAsync(societyId, payment.Id, cancellationToken);
        await RefreshInvoiceStatusesAsync(originalAllocations.Select(item => item.InvoiceId).Distinct(),
            societyId, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        Payment? replacement = null;
        FinancialPaymentSnapshot? replacementSnapshot = null;
        if (request.Replacement is not null)
        {
            var correction = ToCreatePayment(request.Replacement);
            replacement = await CreatePaymentAsync(
                actorId, traceId, societyId, correction, cancellationToken);
            adjustment.ReplacementPaymentId = replacement.Id;
            await db.SaveChangesAsync(cancellationToken);
            replacementSnapshot = await SnapshotAsync(replacement.Id, societyId, cancellationToken);
            adjustment.CorrectionSnapshot = JsonSerializer.Serialize(replacementSnapshot, JsonOptions);
        }
        await db.SaveChangesAsync(cancellationToken);
        audit.Stage(new AuditEvent
        {
            Id = Guid.NewGuid(), SocietyId = societyId, ActorId = actorId,
            Action = replacement is null ? "Cancel" : "Replace", ResourceType = "FinancialAdjustment",
            ResourceId = adjustment.Id, OccurredAt = adjustment.CreatedAt,
            Outcome = AuditOutcome.Succeeded, TraceId = traceId
        });
        await db.SaveChangesAsync(cancellationToken);
        return new FinancialAdjustmentRecord(
            adjustment.Id, adjustment.OriginalPaymentId, adjustment.ReplacementPaymentId,
            adjustment.Reason, originalSnapshot, replacementSnapshot, adjustment.CreatedAt);
    }

    public async Task<FinancialAdjustmentPage> ListAdjustmentsAsync(
        string userId, IReadOnlyList<string> roles, Guid societyId, int page, int pageSize,
        CancellationToken cancellationToken)
    {
        ValidatePage(page, pageSize);
        var adjustments = await db.FinancialAdjustments.AsNoTracking()
            .Where(item => item.SocietyId == societyId)
            .OrderByDescending(item => item.CreatedAt).ThenBy(item => item.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);
        var total = await db.FinancialAdjustments.CountAsync(
            item => item.SocietyId == societyId, cancellationToken);
        var items = adjustments.Select(item => new FinancialAdjustmentRecord(
            item.Id, item.OriginalPaymentId, item.ReplacementPaymentId, item.Reason,
            JsonSerializer.Deserialize<FinancialPaymentSnapshot>(item.OriginalSnapshot, JsonOptions)!,
            item.ReplacementPaymentId is null ? null :
                JsonSerializer.Deserialize<FinancialPaymentSnapshot>(item.CorrectionSnapshot, JsonOptions),
            item.CreatedAt)).ToList();
        return new FinancialAdjustmentPage(items, page, pageSize, total);
    }

    public async Task ApplyToInvoiceAsync(
        string actorId, string traceId, Guid invoiceId, Guid societyId, Guid flatId,
        CancellationToken cancellationToken)
    {
        await LockFlatAsync(flatId, cancellationToken);
        await ApplyAvailableAdvanceAsync(
            societyId, flatId, actorId, invoiceId == Guid.Empty ? null : invoiceId, cancellationToken);
        await RefreshInvoiceStatusesAsync([invoiceId], societyId, cancellationToken);
        audit.Stage(new AuditEvent
        {
            Id = Guid.NewGuid(), SocietyId = societyId, ActorId = actorId,
            Action = "ApplyAdvance", ResourceType = "Invoice", ResourceId = invoiceId,
            OccurredAt = timeProvider.GetUtcNow(), Outcome = AuditOutcome.Succeeded, TraceId = traceId
        });
    }

    private async Task<Payment> CreatePaymentAsync(
        string actorId, string traceId, Guid societyId, CreatePayment request,
        CancellationToken cancellationToken, Guid? targetInvoiceId = null)
    {
        if (!await db.Flats.AnyAsync(
                item => item.Id == request.FlatId && item.SocietyId == societyId, cancellationToken))
            throw new PaymentValidationException("The flat does not belong to this society.");
        var externalReference = request.ExternalReference?.Trim();
        if (externalReference is not null)
        {
            await LockExternalReferenceAsync(societyId, externalReference, cancellationToken);
        }
        if (externalReference is not null &&
            await db.Payments.AnyAsync(item => item.SocietyId == societyId &&
                item.ExternalReference == externalReference, cancellationToken))
            throw new DuplicatePaymentReferenceException(
                "The bank transaction ID has already been recorded in this society.");
        await ApplyAvailableAdvanceAsync(societyId, request.FlatId, actorId, null, cancellationToken);
        var payment = new Payment
        {
            Id = Guid.NewGuid(), SocietyId = societyId, FlatId = request.FlatId,
            PaymentDate = request.PaymentDate, Amount = request.Amount, Currency = "INR",
            Mode = request.Mode.Trim(), PayerReference = request.PayerReference.Trim(),
            ExternalReference = externalReference, Status = PaymentStatus.Recorded,
            CreatedAt = timeProvider.GetUtcNow(), CreatedBy = actorId
        };
        db.Payments.Add(payment);
        var remaining = await AllocateAsync(
            payment, request.Amount, PaymentAllocationSource.Payment, targetInvoiceId,
            actorId, cancellationToken);
        if (remaining > 0)
        {
            var balance = await GetOrCreateAdvanceAsync(societyId, request.FlatId, cancellationToken);
            balance.Amount += remaining;
            balance.UpdatedAt = timeProvider.GetUtcNow();
            db.AdvanceMovements.Add(new AdvanceMovement
            {
                Id = Guid.NewGuid(), SocietyId = societyId, FlatId = request.FlatId,
                SourcePaymentId = payment.Id, Kind = AdvanceMovementKind.Credit,
                Amount = remaining, RunningBalance = balance.Amount,
                CreatedAt = timeProvider.GetUtcNow(), CreatedBy = actorId
            });
        }
        return payment;
    }

    private async Task ApplyAvailableAdvanceAsync(
        Guid societyId, Guid flatId, string actorId, Guid? invoiceId,
        CancellationToken cancellationToken)
    {
        var lots = await db.AdvanceMovements
            .Where(item => item.SocietyId == societyId && item.FlatId == flatId)
            .GroupBy(item => item.SourcePaymentId)
            .Select(group => new
            {
                PaymentId = group.Key,
                Available = group.Sum(item => item.Amount),
                Oldest = group.Min(item => item.CreatedAt)
            })
            .Where(item => item.Available > 0)
            .OrderBy(item => item.Oldest).ThenBy(item => item.PaymentId)
            .ToListAsync(cancellationToken);
        foreach (var lot in lots)
        {
            var payment = await db.Payments.SingleAsync(
                item => item.Id == lot.PaymentId && item.SocietyId == societyId,
                cancellationToken);
            await AllocateAsync(
                payment, lot.Available, PaymentAllocationSource.Advance, invoiceId,
                actorId, cancellationToken);
        }
    }

    private async Task<decimal> AllocateAsync(
        Payment payment, decimal available, PaymentAllocationSource source, Guid? invoiceId,
        string actorId, CancellationToken cancellationToken)
    {
        if (available <= 0)
            return 0;
        var invoiceQuery = db.Invoices.Where(item =>
            item.SocietyId == payment.SocietyId && item.FlatId == payment.FlatId &&
            item.Status != InvoiceStatus.Cancelled);
        if (invoiceId is not null)
            invoiceQuery = invoiceQuery.Where(item => item.Id == invoiceId);
        var invoices = await invoiceQuery
            .OrderBy(item => item.DueDate).ThenBy(item => item.IssueDate).ThenBy(item => item.Id)
            .ToListAsync(cancellationToken);
        var ledger = await LoadLedgerAsync(payment.SocietyId, invoices.Select(item => item.Id).ToList(),
            cancellationToken);
        var remaining = available;
        var balance = source == PaymentAllocationSource.Advance
            ? await GetOrCreateAdvanceAsync(payment.SocietyId, payment.FlatId, cancellationToken)
            : null;
        foreach (var invoice in invoices)
        {
            var penaltySettled = await penalties.SettleAsync(
                actorId, payment.SocietyId, invoice.Id, payment.Id, remaining,
                payment.PaymentDate, source, cancellationToken);
            remaining -= penaltySettled;
            if (remaining <= 0)
                continue;
            var lines = ledger.Lines[invoice.Id].OrderBy(line =>
                    line.Item.CreatedAt).ThenBy(line => line.Item.Id);
            foreach (var line in lines)
            {
                if (remaining <= 0)
                    break;
                var lineOutstanding = line.Item.Amount -
                    ledger.Allocations.GetValueOrDefault(line.Item.Id).Line;
                var taxOutstanding = line.Item.TaxAmount -
                    ledger.Allocations.GetValueOrDefault(line.Item.Id).Tax;
                var outstanding = lineOutstanding + taxOutstanding;
                if (outstanding <= 0)
                    continue;
                var amount = decimal.Min(remaining, outstanding);
                decimal taxAmount;
                decimal lineAmount;
                if (amount == outstanding)
                {
                    lineAmount = lineOutstanding;
                    taxAmount = taxOutstanding;
                }
                else
                {
                    taxAmount = RoundMoney(amount * taxOutstanding / outstanding);
                    taxAmount = decimal.Min(taxAmount, taxOutstanding);
                    lineAmount = amount - taxAmount;
                    if (lineAmount > lineOutstanding)
                    {
                        lineAmount = lineOutstanding;
                        taxAmount = amount - lineAmount;
                    }
                }
                var allocation = new PaymentAllocation
                {
                    Id = Guid.NewGuid(), SocietyId = payment.SocietyId, FlatId = payment.FlatId,
                    PaymentId = payment.Id, InvoiceId = invoice.Id, InvoiceLineId = line.Item.Id,
                    LineAmount = lineAmount, TaxAmount = taxAmount, Amount = amount,
                    Source = source, CreatedAt = timeProvider.GetUtcNow()
                };
                db.PaymentAllocations.Add(allocation);
                ledger.Allocations[line.Item.Id] =
                    new LedgerAmount(
                        ledger.Allocations.GetValueOrDefault(line.Item.Id).Line + lineAmount,
                        ledger.Allocations.GetValueOrDefault(line.Item.Id).Tax + taxAmount);
                remaining -= amount;
                if (source == PaymentAllocationSource.Advance)
                {
                    balance!.Amount -= amount;
                    balance.UpdatedAt = timeProvider.GetUtcNow();
                    if (balance.Amount < 0)
                        throw new InvalidOperationException("Advance allocation exceeded its balance.");
                    db.AdvanceMovements.Add(new AdvanceMovement
                    {
                        Id = Guid.NewGuid(), SocietyId = payment.SocietyId, FlatId = payment.FlatId,
                        SourcePaymentId = payment.Id, InvoiceId = invoice.Id,
                        PaymentAllocationId = allocation.Id, Kind = AdvanceMovementKind.Consumption,
                        Amount = -amount, RunningBalance = balance.Amount,
                        CreatedAt = timeProvider.GetUtcNow(), CreatedBy = actorId
                    });
                }
            }
        }
        foreach (var invoice in invoices)
        {
            SetInvoiceStatus(invoice, ledger);
        }
        return remaining;
    }

    private async Task<Ledger> LoadLedgerAsync(
        Guid societyId, IReadOnlyList<Guid> invoiceIds, CancellationToken cancellationToken)
    {
        var lines = await db.InvoiceLines.Where(item =>
                item.SocietyId == societyId && invoiceIds.Contains(item.InvoiceId))
            .ToListAsync(cancellationToken);
        var allocations = await db.PaymentAllocations.Where(item =>
                item.SocietyId == societyId && invoiceIds.Contains(item.InvoiceId))
            .ToListAsync(cancellationToken);
        var reversals = await db.FinancialAdjustmentAllocations.Where(item =>
                item.SocietyId == societyId && invoiceIds.Contains(item.InvoiceId))
            .ToListAsync(cancellationToken);
        var amounts = allocations.GroupBy(item => item.InvoiceLineId).ToDictionary(
            group => group.Key, group => new LedgerAmount(
                group.Sum(item => item.LineAmount), group.Sum(item => item.TaxAmount)));
        foreach (var group in reversals.GroupBy(item => item.InvoiceLineId))
        {
            var current = amounts.GetValueOrDefault(group.Key);
            amounts[group.Key] = new LedgerAmount(
                current.Line + group.Sum(item => item.LineAmount),
                current.Tax + group.Sum(item => item.TaxAmount));
        }
        return new Ledger(lines.GroupBy(item => item.InvoiceId)
            .ToDictionary(group => group.Key, group =>
                group.Select(item => new LedgerLine(item)).ToList()), amounts);
    }

    private async Task RefreshInvoiceStatusesAsync(
        IEnumerable<Guid> invoiceIds, Guid societyId, CancellationToken cancellationToken)
    {
        var ids = invoiceIds.Distinct().Where(item => item != Guid.Empty).ToList();
        if (ids.Count == 0)
            return;
        var ledger = await LoadLedgerAsync(societyId, ids, cancellationToken);
        var invoices = await db.Invoices.Where(item =>
            item.SocietyId == societyId && ids.Contains(item.Id)).ToListAsync(cancellationToken);
        foreach (var invoice in invoices)
        {
            if (invoice.Status == InvoiceStatus.Cancelled)
                continue;
            var outstanding = ledger.Lines.GetValueOrDefault(invoice.Id, []).Sum(line =>
                line.Item.Amount + line.Item.TaxAmount -
                ledger.Allocations.GetValueOrDefault(line.Item.Id).Line -
                ledger.Allocations.GetValueOrDefault(line.Item.Id).Tax);
            invoice.Status = outstanding <= 0 ? InvoiceStatus.Paid :
                outstanding < invoice.Total ? InvoiceStatus.PartiallyPaid : InvoiceStatus.Issued;
        }
    }

    private static void SetInvoiceStatus(Invoice invoice, Ledger ledger)
    {
        if (invoice.Status == InvoiceStatus.Cancelled)
            return;
        var outstanding = ledger.Lines.GetValueOrDefault(invoice.Id, []).Sum(line =>
            line.Item.Amount + line.Item.TaxAmount -
            ledger.Allocations.GetValueOrDefault(line.Item.Id).Line -
            ledger.Allocations.GetValueOrDefault(line.Item.Id).Tax);
        invoice.Status = outstanding <= 0 ? InvoiceStatus.Paid :
            outstanding < invoice.Total ? InvoiceStatus.PartiallyPaid : InvoiceStatus.Issued;
    }

    private async Task<PaymentRecord> ToRecordAsync(
        Guid paymentId, Guid societyId, CancellationToken cancellationToken)
    {
        var payment = await db.Payments.AsNoTracking().SingleAsync(item =>
            item.Id == paymentId && item.SocietyId == societyId, cancellationToken);
        var allocations = await db.PaymentAllocations.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.PaymentId == paymentId)
            .GroupBy(item => item.InvoiceId)
            .Select(group => new { InvoiceId = group.Key, Amount = group.Sum(item => item.Amount) })
            .OrderBy(item => item.InvoiceId).ToListAsync(cancellationToken);
        var initialAdvance = await db.AdvanceMovements.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.SourcePaymentId == paymentId &&
                item.Kind == AdvanceMovementKind.Credit)
            .SumAsync(item => item.Amount, cancellationToken);
        var resultingBalance = await OutstandingForFlatAsync(
            societyId, payment.FlatId, payment.PaymentDate, cancellationToken);
        var penaltySettled = await db.PenaltySettlements.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.PaymentId == paymentId &&
                item.ReversedAt == null)
            .SumAsync(item => item.Amount + item.TaxAmount, cancellationToken);
        return new PaymentRecord(
            payment.Id, payment.FlatId, payment.PaymentDate.ToString("yyyy-MM-dd"),
            Money(payment.Amount), Money(initialAdvance),
            Money(penaltySettled),
            allocations.Select(item =>
                new PaymentAllocationRecord(item.InvoiceId, Money(item.Amount))).ToList(),
            Money(resultingBalance), payment.Currency);
    }

    private async Task<FinancialPaymentSnapshot> SnapshotAsync(
        Guid paymentId, Guid societyId, CancellationToken cancellationToken)
    {
        var payment = await db.Payments.SingleAsync(item =>
            item.Id == paymentId && item.SocietyId == societyId, cancellationToken);
        var record = await ToRecordAsync(paymentId, societyId, cancellationToken);
        return new FinancialPaymentSnapshot(
            payment.Id, payment.FlatId, record.Date, record.Amount, payment.Currency, payment.Mode,
            payment.PayerReference, payment.ExternalReference, payment.Status.ToString(),
            record.PenaltySettled, record.Allocations);
    }

    private async Task<AdvanceBalance> GetOrCreateAdvanceAsync(
        Guid societyId, Guid flatId, CancellationToken cancellationToken)
    {
        var balance = await db.AdvanceBalances.SingleOrDefaultAsync(item =>
            item.SocietyId == societyId && item.FlatId == flatId, cancellationToken);
        if (balance is not null)
            return balance;
        balance = new AdvanceBalance
        {
            Id = Guid.NewGuid(), SocietyId = societyId, FlatId = flatId,
            Amount = 0, UpdatedAt = timeProvider.GetUtcNow()
        };
        db.AdvanceBalances.Add(balance);
        return balance;
    }

    private async Task<decimal> OutstandingForFlatAsync(
        Guid societyId, Guid flatId, CancellationToken cancellationToken) =>
        await OutstandingForFlatAsync(societyId, flatId, IndiaToday(), cancellationToken);

    private async Task<decimal> OutstandingForFlatAsync(
        Guid societyId, Guid flatId, DateOnly asOfDate, CancellationToken cancellationToken)
    {
        var ids = await db.Invoices.AsNoTracking().Where(item =>
                item.SocietyId == societyId && item.FlatId == flatId &&
                item.Status != InvoiceStatus.Cancelled)
            .Select(item => item.Id).ToListAsync(cancellationToken);
        var ledger = await LoadLedgerAsync(societyId, ids, cancellationToken);
        var original = ledger.Lines.Values.SelectMany(item => item).Sum(line =>
            line.Item.Amount + line.Item.TaxAmount -
            ledger.Allocations.GetValueOrDefault(line.Item.Id).Line -
            ledger.Allocations.GetValueOrDefault(line.Item.Id).Tax);
        var penalty = await PenaltyDueForFlatAsync(
            societyId, flatId, asOfDate, cancellationToken);
        return original + penalty.Due;
    }

    private async Task<(decimal Due, decimal Tax)> PenaltyDueForFlatAsync(
        Guid societyId, Guid flatId, DateOnly asOfDate, CancellationToken cancellationToken)
    {
        var ids = await db.Invoices.AsNoTracking().Where(item =>
                item.SocietyId == societyId && item.FlatId == flatId &&
                item.Status != InvoiceStatus.Cancelled)
            .Select(item => item.Id).ToListAsync(cancellationToken);
        decimal due = 0;
        decimal tax = 0;
        foreach (var invoiceId in ids)
        {
            var projection = await penalties.ProjectAsync(
                societyId, invoiceId, asOfDate, cancellationToken);
            due += projection.Due;
            tax += projection.Tax;
        }
        return (due, tax);
    }

    private async Task<decimal> OriginalOutstandingForFlatAsync(
        Guid societyId, Guid flatId, CancellationToken cancellationToken)
    {
        var ids = await db.Invoices.AsNoTracking().Where(item =>
                item.SocietyId == societyId && item.FlatId == flatId &&
                item.Status != InvoiceStatus.Cancelled)
            .Select(item => item.Id).ToListAsync(cancellationToken);
        var ledger = await LoadLedgerAsync(societyId, ids, cancellationToken);
        return ledger.Lines.Values.SelectMany(item => item).Sum(line =>
            line.Item.Amount + line.Item.TaxAmount -
            ledger.Allocations.GetValueOrDefault(line.Item.Id).Line -
            ledger.Allocations.GetValueOrDefault(line.Item.Id).Tax);
    }

    private async Task<decimal> InvoiceOutstandingAsync(
        Guid societyId, Guid invoiceId, DateOnly asOfDate, CancellationToken cancellationToken)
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
        var penalty = await penalties.ProjectAsync(
            societyId, invoiceId, asOfDate, cancellationToken);
        return decimal.Max(0, original - allocations - reversals) + penalty.Due;
    }

    private DateOnly IndiaToday() =>
        DateOnly.FromDateTime(timeProvider.GetUtcNow().ToOffset(TimeSpan.FromHours(5.5)).DateTime);

    private async Task LockFlatAsync(Guid flatId, CancellationToken cancellationToken)
    {
        var key = $"financial-flat:{flatId:D}";
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellationToken);
    }

    private async Task LockExternalReferenceAsync(
        Guid societyId, string externalReference, CancellationToken cancellationToken)
    {
        var key = $"payment-external-reference:{societyId:D}:{externalReference}";
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellationToken);
    }

    private static CreatePayment ToCreatePayment(PaymentCorrection correction) =>
        new(correction.FlatId, ParseMoney(correction.Amount), ParseDate(correction.PaymentDate),
            correction.Mode, correction.PayerReference, correction.ExternalReference);

    private static void ValidateReplacement(PaymentCorrection? replacement, Guid flatId)
    {
        if (replacement is null)
            return;
        if (replacement.FlatId != flatId)
            throw new PaymentValidationException("A replacement payment must use the original flat.");
        ValidatePayment(ToCreatePayment(replacement));
    }

    private static void ValidatePayment(CreatePayment request)
    {
        if (request.FlatId == Guid.Empty || request.Amount <= 0 ||
            decimal.Round(request.Amount, 2) != request.Amount)
            throw new PaymentValidationException("Amount must be a positive value with two decimal places.");
        if (string.IsNullOrWhiteSpace(request.Mode) || request.Mode.Trim().Length > 50)
            throw new PaymentValidationException("Payment mode is invalid.");
        if (string.IsNullOrWhiteSpace(request.PayerReference) ||
            request.PayerReference.Trim().Length > 200)
            throw new PaymentValidationException("Payer reference is invalid.");
        if (request.ExternalReference is not null &&
            (string.IsNullOrWhiteSpace(request.ExternalReference) ||
             request.ExternalReference.Trim().Length > 200))
            throw new PaymentValidationException("External reference is invalid.");
    }

    private static decimal ParseMoney(string value)
    {
        if (!decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed))
            throw new PaymentValidationException("Amount must be a decimal string.");
        return parsed;
    }

    private static DateOnly ParseDate(string value)
    {
        if (!DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var parsed))
            throw new PaymentValidationException("Payment date must use YYYY-MM-DD.");
        return parsed;
    }

    private static void ValidatePage(int page, int pageSize)
    {
        if (page < 1 || pageSize is < 1 or > 100 ||
            ((long)page - 1) * pageSize > int.MaxValue)
            throw new PaymentValidationException("Invalid pagination.");
    }

    private static decimal RoundMoney(decimal amount) =>
        decimal.Round(amount, 2, MidpointRounding.AwayFromZero);

    private static string Money(decimal amount) =>
        amount.ToString("0.00", CultureInfo.InvariantCulture);

    private readonly record struct LedgerLine(InvoiceLine Item);
    private readonly record struct LedgerAmount(decimal Line, decimal Tax);
    private sealed record Ledger(
        Dictionary<Guid, List<LedgerLine>> Lines, Dictionary<Guid, LedgerAmount> Allocations);
}

public static class ReceiptPdfSerializer
{
    public static byte[] Serialize(PaymentReceiptDetail receipt)
    {
        var pdf = new SocietyDocumentPdf();
        DrawHeader(pdf, receipt);
        DrawReceiptDetails(pdf, receipt);
        pdf.Advance(11);
        DrawAllocationTableHeader(pdf);

        foreach (var allocation in receipt.Allocations)
        {
            var rowHeight = Math.Max(25,
                SocietyDocumentPdf.Wrap(allocation.BillNo, AllocationColumnWidths[0] - 12, 9).Count * 12 + 8);
            if (pdf.WouldOverflow(rowHeight))
            {
                pdf.StartPage();
                DrawHeader(pdf, receipt, continued: true);
                DrawAllocationTableHeader(pdf);
            }
            DrawAllocationRow(pdf, allocation, rowHeight, receipt.Currency);
        }
        if (receipt.Allocations.Count == 0)
        {
            const float rowHeight = 24;
            var top = pdf.Y;
            pdf.DrawRect(SocietyDocumentPdf.Left, top, SocietyDocumentPdf.Width, rowHeight);
            pdf.DrawText("No bill allocation.", SocietyDocumentPdf.Left + 6, top - 15, 9);
            pdf.Advance(rowHeight);
        }

        if (pdf.WouldOverflow(150))
        {
            pdf.StartPage();
            DrawHeader(pdf, receipt, continued: true);
        }
        pdf.Advance(11);
        DrawReceiptTotals(pdf, receipt);
        DrawAmountInWords(pdf, receipt);
        DrawNotesArea(pdf, receipt);
        return pdf.Build();
    }

    private static void DrawHeader(
        SocietyDocumentPdf pdf, PaymentReceiptDetail receipt, bool continued = false) =>
        pdf.DrawSocietyHeader(
            receipt.SocietyName, receipt.SocietyAddress, "Payment Receipt", continued);

    private static void DrawReceiptDetails(SocietyDocumentPdf pdf, PaymentReceiptDetail receipt)
    {
        pdf.DrawDetailsRow(
        [
            ("Receipt No.", receipt.Id.ToString("D")),
            ("Receipt date", FormatDate(receipt.Date))
        ], labelWidthRatio: 0.15f);
        pdf.DrawDetailsRow(
        [
            ("Member", receipt.OwnerNames.Count == 0 ? "-" : string.Join(", ", receipt.OwnerNames)),
            ("Flat No.", receipt.FlatIdentifier)
        ], labelWidthRatio: 0.15f);
        pdf.DrawDetailsRow(
        [
            ("Payer", receipt.PayerReference),
            ("Mode of payment", receipt.Mode)
        ], labelWidthRatio: 0.15f);
        if (!string.IsNullOrWhiteSpace(receipt.ExternalReference))
            pdf.DrawDetailsRow([("Payment reference", receipt.ExternalReference)], labelWidthRatio: 0.15f);
    }

    private static void DrawAllocationTableHeader(SocietyDocumentPdf pdf)
    {
        var widths = AllocationColumnWidths;
        var labels = new[] { "Bill No.", "Amount adjusted", "Penalty adjusted" };
        var top = pdf.Y;
        const float height = 24;
        pdf.DrawRect(SocietyDocumentPdf.Left, top, SocietyDocumentPdf.Width, height);
        DrawVerticals(pdf, widths, top, height);
        var x = SocietyDocumentPdf.Left;
        for (var index = 0; index < labels.Length; index++)
        {
            pdf.DrawText(labels[index], x + 6, top - 15, 9, true);
            x += widths[index];
        }
        pdf.Advance(height);
    }

    private static void DrawAllocationRow(
        SocietyDocumentPdf pdf, PaymentReceiptAllocationRecord allocation,
        float height, string currency)
    {
        var widths = AllocationColumnWidths;
        var top = pdf.Y;
        pdf.DrawRect(SocietyDocumentPdf.Left, top, SocietyDocumentPdf.Width, height);
        DrawVerticals(pdf, widths, top, height);
        var baseline = top - 15;
        var billLines = SocietyDocumentPdf.Wrap(allocation.BillNo, widths[0] - 12, 9);
        for (var index = 0; index < billLines.Count; index++)
            pdf.DrawText(billLines[index], SocietyDocumentPdf.Left + 6, baseline - index * 12, 9);
        var amountColumn = SocietyDocumentPdf.Left + widths[0];
        pdf.DrawRightCurrencyText(allocation.Amount, currency,
            amountColumn + widths[1] - 6, baseline, 9);
        var penaltyColumn = amountColumn + widths[1];
        pdf.DrawRightCurrencyText(allocation.PenaltySettled, currency,
            penaltyColumn + widths[2] - 6, baseline, 9);
        pdf.Advance(height);
    }

    private static void DrawReceiptTotals(SocietyDocumentPdf pdf, PaymentReceiptDetail receipt)
    {
        DrawTotalRow(pdf, "Amount received", receipt.Amount, receipt.Currency, bold: true);
        if (decimal.TryParse(receipt.PenaltySettled, NumberStyles.Number,
                CultureInfo.InvariantCulture, out var penalty) && penalty > 0)
            DrawTotalRow(pdf, "Penalty adjusted", receipt.PenaltySettled, receipt.Currency);
        if (decimal.TryParse(receipt.ResultingBalance, NumberStyles.Number,
                CultureInfo.InvariantCulture, out var outstanding) && outstanding > 0)
            DrawTotalRow(pdf, "Outstanding after payment", receipt.ResultingBalance, receipt.Currency);
        if (decimal.TryParse(receipt.Advance, NumberStyles.Number,
                CultureInfo.InvariantCulture, out var advance) && advance > 0)
            DrawTotalRow(pdf, "Advance retained", receipt.Advance, receipt.Currency);
    }

    private static void DrawTotalRow(
        SocietyDocumentPdf pdf, string label, string amount, string currency, bool bold = false)
    {
        var top = pdf.Y;
        const float height = 21;
        var left = SocietyDocumentPdf.Left + SocietyDocumentPdf.Width - SocietyDocumentPdf.TotalsWidth;
        var amountColumn = left + SocietyDocumentPdf.TotalsLabelWidth;
        pdf.DrawRect(left, top, SocietyDocumentPdf.TotalsWidth, height);
        pdf.DrawLine(amountColumn, top, amountColumn, top - height);
        pdf.DrawText(label, left + 7, top - 14, 9, bold);
        pdf.DrawRightCurrencyText(amount, currency,
            left + SocietyDocumentPdf.TotalsWidth - 7, top - 14, 9, bold);
        pdf.Advance(height);
    }

    private static void DrawAmountInWords(SocietyDocumentPdf pdf, PaymentReceiptDetail receipt)
    {
        var lines = SocietyDocumentPdf.Wrap(receipt.AmountInWords, SocietyDocumentPdf.Width - 95, 9);
        var height = Math.Max(28, lines.Count * 12 + 12);
        if (pdf.WouldOverflow(height + 45))
        {
            pdf.StartPage();
            DrawHeader(pdf, receipt, continued: true);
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

    private static void DrawNotesArea(SocietyDocumentPdf pdf, PaymentReceiptDetail receipt)
    {
        const float height = 44;
        if (pdf.WouldOverflow(height))
        {
            pdf.StartPage();
            DrawHeader(pdf, receipt, continued: true);
        }
        var top = pdf.Y;
        pdf.DrawRect(SocietyDocumentPdf.Left, top, SocietyDocumentPdf.Width, height);
        pdf.DrawText("Notes", SocietyDocumentPdf.Left + 6, top - 15, 9, true);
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

    private static string FormatDate(string value) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var date)
            ? date.ToString("dd MMM yyyy", CultureInfo.InvariantCulture)
            : value;

    private static readonly float[] AllocationColumnWidths = [261.5f, 87.17f, 174.33f];
}
