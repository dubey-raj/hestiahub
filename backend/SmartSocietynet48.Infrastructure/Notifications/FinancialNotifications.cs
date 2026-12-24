using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SmartSociety.Application.Billing;
using SmartSociety.Application.Notifications;
using SmartSociety.Application.Payments;
using SmartSocietynet48.Infrastructure.Persistence;

namespace SmartSocietynet48.Infrastructure.Notifications
{
    public sealed class FinancialNotifications :
        IInvoiceNotifications, IPaymentNotifications
    {
        private readonly DatabaseScope _database;
        private readonly NotificationStore _notifications;

        public FinancialNotifications(
            DatabaseScope database, NotificationStore notifications)
        {
            _database = database ?? throw new ArgumentNullException(nameof(database));
            _notifications = notifications ??
                throw new ArgumentNullException(nameof(notifications));
        }

        public async Task SendIssuedAsync(
            Guid societyId, InvoiceDetail invoice, byte[] invoicePdf,
            CancellationToken cancellationToken)
        {
            var recipients = await RecipientsAsync(
                societyId, invoice.FlatId, cancellationToken);
            var email = recipients.ToDictionary(
                recipient => recipient,
                recipient => new NotificationEmailContent(
                    "Invoice " + invoice.Id.ToString("D"),
                    "A maintenance invoice is available for flat " +
                    invoice.FlatIdentifier + ".",
                    new[]
                    {
                        new NotificationEmailAttachment(
                            "invoice-" + invoice.Id.ToString("D") + ".pdf",
                            "application/pdf", invoicePdf)
                    }),
                StringComparer.Ordinal);
            await _notifications.DeliverInAppAsync(
                societyId, recipients, "InvoiceIssued", invoice.Id, null,
                "Invoice issued",
                "Invoice " + invoice.Id.ToString("D") +
                " was issued for " + invoice.TotalPayable.ToString(
                    "0.00", CultureInfo.InvariantCulture) + " INR.",
                email, cancellationToken);
        }

        public async Task SendRecordedAsync(
            Guid societyId, PaymentReceiptDetail receipt, byte[] receiptPdf,
            CancellationToken cancellationToken)
        {
            var recipients = await RecipientsAsync(
                societyId, receipt.FlatId, cancellationToken);
            var email = recipients.ToDictionary(
                recipient => recipient,
                recipient => new NotificationEmailContent(
                    "Payment receipt " + receipt.Id.ToString("D"),
                    "A payment receipt is available for flat " +
                    receipt.FlatIdentifier + ".",
                    new[]
                    {
                        new NotificationEmailAttachment(
                            "receipt-" + receipt.Id.ToString("D") + ".pdf",
                            "application/pdf", receiptPdf)
                    }),
                StringComparer.Ordinal);
            await _notifications.DeliverInAppAsync(
                societyId, recipients, "PaymentRecorded", null, receipt.Id,
                "Payment recorded",
                "Payment " + receipt.Amount + " INR was recorded on " +
                receipt.Date + ".",
                email, cancellationToken);
        }

        private async Task<IReadOnlyList<string>> RecipientsAsync(
            Guid societyId, Guid flatId, CancellationToken cancellationToken)
        {
            var owned = await _database.QueryAsync<string>(
                @"SELECT DISTINCT LOWER(CONVERT(nvarchar(36), r.""UserId""))
                  FROM ""Ownerships"" o
                  JOIN ""Residents"" r ON r.""Id"" = o.""ResidentId""
                    AND r.""SocietyId"" = o.""SocietyId""
                  WHERE o.""SocietyId"" = @SocietyId AND o.""FlatId"" = @FlatId
                    AND r.""UserId"" IS NOT NULL
                    AND (o.""EffectiveUntil"" IS NULL OR o.""EffectiveUntil"" >= @Today)",
                new
                {
                    SocietyId = societyId,
                    FlatId = flatId,
                    Today = DateTime.UtcNow.Date
                }, cancellationToken);
            var administrators = await _database.QueryAsync<string>(
                @"SELECT DISTINCT LOWER(CONVERT(nvarchar(36), m.""UserId""))
                  FROM ""SocietyMemberships"" m
                  JOIN ""SocietyRoleAssignments"" a ON a.""MembershipId"" = m.""Id""
                  WHERE m.""SocietyId"" = @SocietyId
                    AND m.""Status"" = 'Active'
                    AND a.""Role"" IN ('SocietyAdministrator', 'Treasurer')
                    AND a.""EffectiveFrom"" <= @Today
                    AND (a.""EffectiveUntil"" IS NULL OR a.""EffectiveUntil"" >= @Today)",
                new { SocietyId = societyId, Today = DateTime.UtcNow.Date },
                cancellationToken);
            return owned.Concat(administrators)
                .Where(item => !string.IsNullOrWhiteSpace(item))
                .Distinct(StringComparer.Ordinal)
                .ToList();
        }
    }
}
