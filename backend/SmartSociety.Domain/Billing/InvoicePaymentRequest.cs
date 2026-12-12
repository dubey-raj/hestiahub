namespace SmartSociety.Domain.Billing;

public sealed class InvoicePaymentRequest
{
    public Guid Id { get; set; }
    public Guid SocietyId { get; set; }
    public Guid InvoiceId { get; set; }
    public required string Reference { get; set; }
    public decimal Amount { get; set; }
    public required string Currency { get; set; }
    public required string RecipientVpa { get; set; }
    public bool IsCurrent { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? SupersededAt { get; set; }
}
