using SmartSociety.Application.Auditing;
using SmartSociety.Domain.Auditing;

namespace SmartSociety.Application.Billing;

public interface IInvoiceNotifications
{
    Task SendIssuedAsync(
        Guid societyId, InvoiceDetail invoice, byte[] invoicePdf,
        CancellationToken cancellationToken);
}
