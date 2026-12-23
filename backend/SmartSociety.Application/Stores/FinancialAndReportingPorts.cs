using SmartSociety.Application.Notifications;
using SmartSociety.Application.Payments;
using SmartSociety.Application.Reports;
using SmartSociety.Domain.Billing;
using SmartSociety.Domain.Notifications;
using SmartSociety.Domain.Payments;

namespace SmartSociety.Application.Stores;

public interface IBillingStore
{
    Task<IReadOnlyList<ChargeRule>> ListChargeRulesAsync(
        Guid societyId, CancellationToken cancellationToken);

    Task<IReadOnlyList<BillingCycle>> ListBillingCyclesAsync(
        Guid societyId, CancellationToken cancellationToken);

    Task<Invoice?> FindInvoiceAsync(
        Guid societyId, Guid invoiceId, CancellationToken cancellationToken);

    Task<IReadOnlyList<InvoicePaymentRequest>> ListInvoiceRequestsAsync(
        Guid invoiceId, CancellationToken cancellationToken);

    Task AddChargeRuleAsync(ChargeRule chargeRule, CancellationToken cancellationToken);

    Task AddBillingCycleAsync(BillingCycle cycle, CancellationToken cancellationToken);

    Task AddInvoiceAsync(
        Invoice invoice, IReadOnlyList<InvoiceLine> lines, CancellationToken cancellationToken);
}

public interface IPaymentStore
{
    Task<Payment?> FindPaymentAsync(
        Guid societyId, Guid paymentId, CancellationToken cancellationToken);

    Task<IReadOnlyList<PaymentAllocation>> ListAllocationsAsync(
        Guid societyId, Guid paymentId, CancellationToken cancellationToken);

    Task<decimal> GetAdvanceBalanceAsync(
        Guid societyId, Guid flatId, CancellationToken cancellationToken);

    Task AddPaymentAsync(
        Payment payment,
        IReadOnlyList<PaymentAllocation> allocations,
        CancellationToken cancellationToken);

    Task AddAdjustmentAsync(
        FinancialAdjustment adjustment,
        IReadOnlyList<FinancialAdjustmentAllocation> allocations,
        CancellationToken cancellationToken);
}

public interface INotificationStore
{
    Task<NotificationPage> ListForUserAsync(
        string recipientUserId, int page, int pageSize, CancellationToken cancellationToken);

    Task<bool> MarkAsReadAsync(
        string recipientUserId, Guid notificationId, CancellationToken cancellationToken);

    Task<bool> DeleteReadAsync(
        string recipientUserId, Guid notificationId, CancellationToken cancellationToken);

    Task AddAsync(Notification notification, CancellationToken cancellationToken);

    Task RecordDeliveryFailureAsync(
        NotificationDeliveryFailure failure, CancellationToken cancellationToken);
}

public interface IReportExportStore
{
    Task<ReportPage> ReadAsync(
        string actorId,
        IReadOnlyList<string> roles,
        Guid societyId,
        ReportFilter filter,
        CancellationToken cancellationToken);

    Task<ReportExport> ExportAsync(
        string actorId,
        IReadOnlyList<string> roles,
        Guid societyId,
        ReportFilter filter,
        string format,
        CancellationToken cancellationToken);
}
