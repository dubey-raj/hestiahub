using Microsoft.EntityFrameworkCore;
using SmartSociety.Application.Auditing;
using SmartSociety.Application.Billing;
using SmartSociety.Application.Infrastructure;
using SmartSociety.Domain.Auditing;
using SmartSociety.Domain.Billing;
using SmartSociety.Domain.Payments;
using SmartSociety.Infrastructure.Persistence;

namespace SmartSociety.Infrastructure.Billing;

public sealed class PenaltyCalculator(
    SocietyDbContext db, SmartSociety.Application.Auditing.IAuditWriter audit, IClock clock,
    BillingWorkflows workflows) : IPenaltyCalculator
{
    public async Task<PenaltyProjection> ProjectAsync(
        Guid societyId, Guid invoiceId, CivilDate asOfDate, CancellationToken cancellationToken)
    {
        var invoice = await db.Invoices.AsNoTracking().SingleOrDefaultAsync(
            item => item.Id == invoiceId && item.SocietyId == societyId, cancellationToken);
        if (invoice is null)
            throw new BillingValidationException("The invoice does not belong to this society.");

        var originalOutstanding = await OriginalOutstandingAsync(
            societyId, invoiceId, asOfDate, cancellationToken);
        var accrualThrough = asOfDate;
        if (originalOutstanding <= 0)
        {
            var fullyPaid = await FirstOriginalPaymentCompletionDateAsync(
                societyId, invoiceId, cancellationToken);
            if (fullyPaid is not null && fullyPaid < accrualThrough)
                accrualThrough = fullyPaid.Value;
        }

        var policies = await db.PenaltyPolicies.AsNoTracking()
            .Where(item => item.SocietyId == societyId)
            .Select(item => new PenaltyPolicyWindow(
                item.Id,
                item.MonthlyAmount,
                item.TaxRate,
                item.EffectiveFrom,
                item.EffectiveUntil))
            .ToListAsync(cancellationToken);

        var settledParts = await db.PenaltySettlements.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.InvoiceId == invoiceId &&
                item.ReversedAt == null && item.SettlementDate <= asOfDate)
            .GroupBy(_ => 1)
            .Select(group => new
            {
                Principal = group.Sum(item => item.Amount),
                Tax = group.Sum(item => item.TaxAmount)
            })
            .SingleOrDefaultAsync(cancellationToken);
        var settledPrincipal = settledParts?.Principal ?? 0;
        var settledTax = settledParts?.Tax ?? 0;
        return workflows.CalculatePenalty(
            invoice.DueDate,
            accrualThrough,
            asOfDate,
            policies,
            settledPrincipal,
            settledTax);
    }

    public async Task<PenaltyPolicyRecord?> GetPolicyAsync(
        Guid societyId, CancellationToken cancellationToken)
    {
        var today = IndiaToday();
        var policy = await db.PenaltyPolicies.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.EffectiveFrom <= today &&
                (item.EffectiveUntil == null || item.EffectiveUntil >= today))
            .OrderByDescending(item => item.EffectiveFrom).FirstOrDefaultAsync(cancellationToken);
        return policy is null ? null : new PenaltyPolicyRecord(
            policy.MonthlyAmount, policy.TaxRate, policy.EffectiveFrom, policy.EffectiveUntil);
    }

    public async Task<PenaltyPolicyRecord> SetPolicyAsync(
        string actorId, string traceId, Guid societyId, UpsertPenaltyPolicy request,
        CancellationToken cancellationToken)
    {
        workflows.ValidatePenaltyPolicy(request);

        var lockKey = $"penalty-policy:{societyId:D}";
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({lockKey}, 0))",
            cancellationToken);
        var latest = await db.PenaltyPolicies
            .Where(item => item.SocietyId == societyId)
            .OrderByDescending(item => item.EffectiveFrom).FirstOrDefaultAsync(cancellationToken);
        if (latest is not null && request.EffectiveFrom < latest.EffectiveFrom)
            throw new BillingValidationException(
                "Penalty policy changes cannot precede the latest effective policy.");
        var current = latest?.EffectiveUntil == null ? latest : null;
        if (current is not null)
            current.EffectiveUntil = request.EffectiveFrom.AddDays(-1);
        if (await db.PenaltyPolicies.AnyAsync(item =>
                item.SocietyId == societyId && item.EffectiveFrom == request.EffectiveFrom,
                cancellationToken))
            throw new BillingValidationException(
                "A penalty policy already starts on the requested effective date.");
        var policy = new PenaltyPolicy
        {
            Id = Guid.NewGuid(), SocietyId = societyId, MonthlyAmount = request.MonthlyAmount,
            TaxRate = request.TaxRate, EffectiveFrom = request.EffectiveFrom,
            CreatedAt = clock.UtcNow, CreatedBy = actorId
        };
        db.PenaltyPolicies.Add(policy);
        audit.Stage(new AuditEvent
        {
            Id = Guid.NewGuid(), SocietyId = societyId, ActorId = actorId,
            Action = "Update", ResourceType = "PenaltyPolicy", ResourceId = policy.Id,
            OccurredAt = policy.CreatedAt, Outcome = AuditOutcome.Succeeded, TraceId = traceId
        });
        await db.SaveChangesAsync(cancellationToken);
        return new PenaltyPolicyRecord(
            policy.MonthlyAmount, policy.TaxRate, policy.EffectiveFrom, policy.EffectiveUntil);
    }

    public async Task<decimal> SettleAsync(
        string actorId, Guid societyId, Guid invoiceId, Guid paymentId,
        decimal available, CivilDate paymentDate, PaymentAllocationSource source,
        CancellationToken cancellationToken)
    {
        if (available <= 0)
            return 0;
        var projection = await ProjectAsync(societyId, invoiceId, paymentDate, cancellationToken);
        var amount = decimal.Min(available, projection.Due);
        if (amount <= 0)
            return 0;
        var taxPortion = projection.Due == projection.Tax ? amount :
            workflows.RoundCurrency(amount * projection.Tax / projection.Due);
        taxPortion = decimal.Min(taxPortion, projection.Tax);
        var principal = amount - taxPortion;
        db.PenaltySettlements.Add(new PenaltySettlement
        {
            Id = Guid.NewGuid(), SocietyId = societyId, InvoiceId = invoiceId, PaymentId = paymentId,
            SettlementDate = paymentDate, Amount = principal, TaxAmount = taxPortion,
            Source = source, CreatedAt = clock.UtcNow
        });
        return amount;
    }

    public async Task ReverseSettlementAsync(
        Guid societyId, Guid paymentId, CancellationToken cancellationToken)
    {
        var settlements = await db.PenaltySettlements.Where(item =>
            item.SocietyId == societyId && item.PaymentId == paymentId && item.ReversedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var settlement in settlements)
            settlement.ReversedAt = clock.UtcNow;
    }

    private async Task<decimal> OriginalOutstandingAsync(
        Guid societyId, Guid invoiceId, CivilDate asOfDate, CancellationToken cancellationToken)
    {
        var lines = await db.InvoiceLines.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.InvoiceId == invoiceId)
            .SumAsync(item => item.Amount + item.TaxAmount, cancellationToken);
        var allocations = await (
            from allocation in db.PaymentAllocations.AsNoTracking()
            join payment in db.Payments.AsNoTracking()
                on new { allocation.PaymentId, allocation.SocietyId }
                equals new { PaymentId = payment.Id, payment.SocietyId }
            join reversal in db.FinancialAdjustmentAllocations.AsNoTracking()
                on allocation.Id equals reversal.OriginalAllocationId into reversals
            from reversal in reversals.DefaultIfEmpty()
            where allocation.SocietyId == societyId && allocation.InvoiceId == invoiceId &&
                payment.PaymentDate <= asOfDate && payment.Status == PaymentStatus.Recorded
            select allocation.Amount + (reversal == null ? 0 : reversal.Amount))
            .SumAsync(cancellationToken);
        return decimal.Max(0, lines - allocations);
    }

    private async Task<CivilDate?> FirstOriginalPaymentCompletionDateAsync(
        Guid societyId, Guid invoiceId, CancellationToken cancellationToken)
    {
        var dates = await (
            from payment in db.Payments.AsNoTracking()
            where payment.SocietyId == societyId && payment.Status == PaymentStatus.Recorded &&
                db.PaymentAllocations.Any(allocation =>
                    allocation.SocietyId == societyId && allocation.PaymentId == payment.Id &&
                    allocation.InvoiceId == invoiceId)
            select payment.PaymentDate).Distinct().OrderBy(date => date).ToListAsync(cancellationToken);
        foreach (var date in dates)
        {
            if (await OriginalOutstandingAsync(societyId, invoiceId, date, cancellationToken) <= 0)
                return date;
        }
        return null;
    }

    private CivilDate IndiaToday() => clock.IndiaToday();
}

