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
    CivilDate AsOfDate);

public sealed record PenaltyPolicyRecord(
    decimal MonthlyAmount,
    decimal TaxRate,
    CivilDate EffectiveFrom,
    CivilDate? EffectiveUntil);

public sealed record UpsertPenaltyPolicy(
    decimal MonthlyAmount,
    decimal TaxRate,
    CivilDate EffectiveFrom);

public interface IPenaltyCalculator
{
    Task<PenaltyProjection> ProjectAsync(
        Guid societyId, Guid invoiceId, CivilDate asOfDate, CancellationToken cancellationToken);
    Task<PenaltyPolicyRecord?> GetPolicyAsync(Guid societyId, CancellationToken cancellationToken);
    Task<PenaltyPolicyRecord> SetPolicyAsync(
        string actorId, string traceId, Guid societyId, UpsertPenaltyPolicy request,
        CancellationToken cancellationToken);
    Task<decimal> SettleAsync(
        string actorId, Guid societyId, Guid invoiceId, Guid paymentId,
        decimal available, CivilDate paymentDate, PaymentAllocationSource source,
        CancellationToken cancellationToken);
    Task ReverseSettlementAsync(
        Guid societyId, Guid paymentId, CancellationToken cancellationToken);
}
