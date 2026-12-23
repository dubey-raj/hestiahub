namespace SmartSociety.Application.Payments;

public sealed record PaymentAllocationRecord(
    Guid InvoiceId, string Amount);

public sealed record PaymentRecord(
    Guid Id, Guid FlatId, string Date, string Amount, string Advance, string PenaltySettled,
    IReadOnlyList<PaymentAllocationRecord> Allocations, string ResultingBalance, string Currency);

public sealed record PaymentReceiptAllocationRecord(
    Guid InvoiceId, string BillNo, string Amount, string PenaltySettled);

public sealed record PaymentReceiptDetail(
    Guid Id, Guid FlatId, string SocietyName, string SocietyAddress, string FlatIdentifier,
    IReadOnlyList<string> OwnerNames, string Date, string Amount, string AmountInWords,
    string Mode, string PayerReference, string? ExternalReference, string Advance,
    string PenaltySettled, string ResultingBalance,
    IReadOnlyList<PaymentReceiptAllocationRecord> Allocations, string Currency);

public sealed record PaymentHistoryRecord(
    Guid Id, Guid FlatId, string FlatIdentifier, string Date, string Amount, string Advance,
    string Mode, string PayerReference, string? ExternalReference, string PenaltySettled,
    IReadOnlyList<PaymentAllocationRecord> Allocations, string ResultingBalance, string Currency);

public sealed record PaymentPage(
    IReadOnlyList<PaymentHistoryRecord> Items, int Page, int PageSize, int Total);

public sealed record FlatBalanceRecord(
    Guid FlatId, string FlatIdentifier, string OriginalOutstanding, string PenaltyDue,
    string PenaltyTaxDue, string Outstanding, string Advance);

public sealed record PaymentCorrection(
    Guid FlatId, string Amount, string PaymentDate, string Mode,
    string PayerReference, string? ExternalReference);

public sealed record FinancialAdjustmentRecord(
    Guid Id, Guid OriginalPaymentId, Guid? ReplacementPaymentId, string Reason,
    FinancialPaymentSnapshot Original, FinancialPaymentSnapshot? Correction,
    DateTimeOffset CreatedAt);

public sealed record FinancialPaymentSnapshot(
    Guid Id, Guid FlatId, string PaymentDate, string Amount, string Currency, string Mode,
    string PayerReference, string? ExternalReference, string Status, string PenaltySettled,
    IReadOnlyList<PaymentAllocationRecord> Allocations);

public sealed record FinancialAdjustmentPage(
    IReadOnlyList<FinancialAdjustmentRecord> Items, int Page, int PageSize, int Total);

public sealed record CreatePayment(
    Guid FlatId, decimal Amount, CivilDate PaymentDate, string Mode,
    string PayerReference, string? ExternalReference);

public sealed record CreateUpiPaymentReconciliation(
    string RequestReference, string BankTransactionId, CivilDate StatementDate, decimal Amount);

public sealed record UpiPaymentReconciliationRecord(
    Guid PaymentId, Guid InvoiceId, string RequestReference, string BankTransactionId,
    string Amount, string InvoiceOutstanding, string FlatCreditCreated, string CreatedBy);

public sealed record CreateFinancialAdjustment(
    Guid OriginalPaymentId, string Reason, PaymentCorrection? Replacement);

public class PaymentValidationException(string message) : InvalidOperationException(message);

public sealed class DuplicatePaymentReferenceException(string message)
    : PaymentValidationException(message);

public interface IPaymentService
{
    Task<PaymentRecord> RecordAsync(
        string actorId, string traceId, Guid societyId, CreatePayment request,
        CancellationToken cancellationToken);
    Task<UpiPaymentReconciliationRecord?> ReconcileUpiAsync(
        string actorId, string traceId, Guid societyId,
        CreateUpiPaymentReconciliation request, CancellationToken cancellationToken);
    Task<PaymentPage> ListAsync(
        string userId, IReadOnlyList<string> roles, Guid societyId, int page, int pageSize,
        CancellationToken cancellationToken);
    Task<FlatBalanceRecord?> GetBalanceAsync(
        Guid societyId, Guid flatId, CancellationToken cancellationToken);
    Task<PaymentReceiptDetail?> GetReceiptDetailAsync(
        Guid societyId, Guid paymentId, CancellationToken cancellationToken);
    Task<byte[]?> GetReceiptAsync(
        Guid societyId, Guid paymentId, CancellationToken cancellationToken);
    Task<FinancialAdjustmentRecord> AdjustAsync(
        string actorId, string traceId, Guid societyId, CreateFinancialAdjustment request,
        CancellationToken cancellationToken);
    Task<FinancialAdjustmentPage> ListAdjustmentsAsync(
        string userId, IReadOnlyList<string> roles, Guid societyId, int page, int pageSize,
        CancellationToken cancellationToken);
}

public interface IAdvanceAllocator
{
    Task ApplyToInvoiceAsync(
        string actorId, string traceId, Guid invoiceId, Guid societyId, Guid flatId,
        CancellationToken cancellationToken);
}

public interface IPaymentNotifications
{
    Task SendRecordedAsync(
        Guid societyId, PaymentReceiptDetail receipt, byte[] receiptPdf,
        CancellationToken cancellationToken);
}
