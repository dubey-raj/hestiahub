namespace SmartSociety.Application.Billing;

public sealed record InvoicePaymentRequestRecord(
    Guid RequestId, Guid InvoiceId, string Reference, string Amount, string Currency,
    string RecipientVpa, string UpiUri, string QrCodeSvg);

public sealed record InvoicePaymentRequestAvailability(
    bool Available, string? Reason, InvoicePaymentRequestRecord? Request);

public sealed record InvoicePaymentReferenceRecord(
    Guid RequestId, Guid InvoiceId, Guid FlatId, string Reference, string Amount,
    string Currency, string RecipientVpa, bool IsCurrent, DateTimeOffset CreatedAt);

public interface IInvoicePaymentRequestService
{
    Task<InvoicePaymentRequestAvailability> EnsureCurrentAsync(
        Guid societyId, InvoiceDetail invoice, CancellationToken cancellationToken);

    Task<InvoicePaymentReferenceRecord?> GetByReferenceAsync(
        Guid societyId, string reference, CancellationToken cancellationToken);
}
