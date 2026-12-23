namespace SmartSociety.Domain.Payments;

public enum PaymentStatus
{
    Recorded = 1,
    Reversed = 2
}

public enum PaymentAllocationSource
{
    Payment = 1,
    Advance = 2
}

public enum AdvanceMovementKind
{
    Credit = 1,
    Consumption = 2,
    Reversal = 3
}

public sealed class Payment
{
    public Guid Id { get; set; }
    public Guid SocietyId { get; set; }
    public Guid FlatId { get; set; }
    public CivilDate PaymentDate { get; set; }
    public decimal Amount { get; set; }
    public required string Currency { get; set; }
    public required string Mode { get; set; }
    public required string PayerReference { get; set; }
    public string? ExternalReference { get; set; }
    public PaymentStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public required string CreatedBy { get; set; }
    public DateTimeOffset? ReversedAt { get; set; }
}

public sealed class PaymentAllocation
{
    public Guid Id { get; set; }
    public Guid SocietyId { get; set; }
    public Guid FlatId { get; set; }
    public Guid PaymentId { get; set; }
    public Guid InvoiceId { get; set; }
    public Guid InvoiceLineId { get; set; }
    public decimal LineAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal Amount { get; set; }
    public PaymentAllocationSource Source { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class AdvanceBalance
{
    public Guid Id { get; set; }
    public Guid SocietyId { get; set; }
    public Guid FlatId { get; set; }
    public decimal Amount { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class AdvanceMovement
{
    public Guid Id { get; set; }
    public Guid SocietyId { get; set; }
    public Guid FlatId { get; set; }
    public Guid SourcePaymentId { get; set; }
    public Guid? InvoiceId { get; set; }
    public Guid? PaymentAllocationId { get; set; }
    public AdvanceMovementKind Kind { get; set; }
    public decimal Amount { get; set; }
    public decimal RunningBalance { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public required string CreatedBy { get; set; }
}

public sealed class FinancialAdjustment
{
    public Guid Id { get; set; }
    public Guid SocietyId { get; set; }
    public Guid FlatId { get; set; }
    public Guid OriginalPaymentId { get; set; }
    public Guid? ReplacementPaymentId { get; set; }
    public required string Reason { get; set; }
    public required string OriginalSnapshot { get; set; }
    public required string CorrectionSnapshot { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public required string CreatedBy { get; set; }
}

public sealed class FinancialAdjustmentAllocation
{
    public Guid Id { get; set; }
    public Guid SocietyId { get; set; }
    public Guid FinancialAdjustmentId { get; set; }
    public Guid OriginalAllocationId { get; set; }
    public Guid InvoiceId { get; set; }
    public Guid InvoiceLineId { get; set; }
    public decimal LineAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal Amount { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
