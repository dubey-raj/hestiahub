using SmartSociety.Domain.Payments;

namespace SmartSociety.Application.Billing;

public sealed record PenaltyProjection(
    decimal MonthlyAmount,
    decimal TaxRate,
    int MissedMonths,
    decimal Accrued,
    decimal Settled,
    decimal Due,
    decimal Tax,
    DateOnly AsOfDate);

public sealed record PenaltyPolicyRecord(
    decimal MonthlyAmount,
    decimal TaxRate,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveUntil);

public sealed record UpsertPenaltyPolicy(
    decimal MonthlyAmount,
    decimal TaxRate,
    DateOnly EffectiveFrom);

public interface IPenaltyCalculator
{
    Task<PenaltyProjection> ProjectAsync(
        Guid societyId, Guid invoiceId, DateOnly asOfDate, CancellationToken cancellationToken);
    Task<PenaltyPolicyRecord?> GetPolicyAsync(Guid societyId, CancellationToken cancellationToken);
    Task<PenaltyPolicyRecord> SetPolicyAsync(
        string actorId, string traceId, Guid societyId, UpsertPenaltyPolicy request,
        CancellationToken cancellationToken);
    Task<decimal> SettleAsync(
        string actorId, Guid societyId, Guid invoiceId, Guid paymentId,
        decimal available, DateOnly paymentDate, PaymentAllocationSource source,
        CancellationToken cancellationToken);
    Task ReverseSettlementAsync(
        Guid societyId, Guid paymentId, CancellationToken cancellationToken);
}
