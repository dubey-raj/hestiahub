using SmartSociety.Domain.Payments;

namespace SmartSociety.Domain.Billing;

public sealed class PenaltySettlement
{
    public Guid Id { get; set; }
    public Guid SocietyId { get; set; }
    public Guid InvoiceId { get; set; }
    public Guid PaymentId { get; set; }
    public CivilDate SettlementDate { get; set; }
    public decimal Amount { get; set; }
    public decimal TaxAmount { get; set; }
    public PaymentAllocationSource Source { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ReversedAt { get; set; }
}
