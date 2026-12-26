using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Mail;
using System.Diagnostics;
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
        private readonly EmailNotificationSender _email;

        public FinancialNotifications(
            DatabaseScope database, NotificationStore notifications,
            EmailNotificationSender email)
        {
            _database = database ?? throw new ArgumentNullException(nameof(database));
            _notifications = notifications ??
                throw new ArgumentNullException(nameof(notifications));
            _email = email ?? throw new ArgumentNullException(nameof(email));
        }

        public async Task SendIssuedAsync(
            Guid societyId, InvoiceDetail invoice, byte[] invoicePdf,
            CancellationToken cancellationToken)
        {
            var recipients = await RecipientsAsync(
                societyId, invoice.FlatId, cancellationToken);
            await _notifications.DeliverInAppAsync(
                societyId, recipients.Where(item => item.UserId != null)
                    .Select(item => item.UserId).Distinct(StringComparer.Ordinal).ToList(),
                "InvoiceIssued", invoice.Id, null,
                "Invoice issued",
                "Invoice " + invoice.Id.ToString("D") +
                " was issued for " + invoice.TotalPayable.ToString(
                    "0.00", CultureInfo.InvariantCulture) + " INR.",
                new Dictionary<string, NotificationEmailContent>(),
                cancellationToken);
            await SendInvoiceEmailsAsync(recipients, invoice, invoicePdf, cancellationToken);
        }

        public async Task SendRecordedAsync(
            Guid societyId, PaymentReceiptDetail receipt, byte[] receiptPdf,
            CancellationToken cancellationToken)
        {
            var recipients = await RecipientsAsync(
                societyId, receipt.FlatId, cancellationToken);
            Trace.TraceInformation(
                "Payment notification owners resolved; payment={0}; flat={1}; owners={2}; emails={3}.",
                receipt.Id, receipt.FlatId, recipients.Count,
                recipients.Count(item => !string.IsNullOrWhiteSpace(item.Email)));
            await _notifications.DeliverInAppAsync(
                societyId, recipients.Where(item => item.UserId != null)
                    .Select(item => item.UserId).Distinct(StringComparer.Ordinal).ToList(),
                "PaymentRecorded", null, receipt.Id,
                "Payment recorded",
                "Payment " + receipt.Amount + " INR was recorded on " +
                receipt.Date + ".",
                new Dictionary<string, NotificationEmailContent>(),
                cancellationToken);
            await SendReceiptEmailsAsync(recipients, receipt, receiptPdf, cancellationToken);
        }

        private async Task<IReadOnlyList<Recipient>> RecipientsAsync(
            Guid societyId, Guid flatId, CancellationToken cancellationToken)
        {
            return await _database.QueryAsync<Recipient>(
                @"SELECT DISTINCT LOWER(CONVERT(nvarchar(36), r.""UserId"")) AS ""UserId"",
                         r.""FullName"",
                         COALESCE(NULLIF(LTRIM(RTRIM(r.""Email"")), ''), u.""Email"") AS ""Email""
                  FROM ""HouseholdAssignments"" h
                  JOIN ""Residents"" r ON r.""Id"" = h.""PersonProfileId""
                    AND r.""SocietyId"" = h.""SocietyId""
                  LEFT JOIN ""AspNetUsers"" u ON u.""Id"" = r.""UserId""
                  WHERE h.""SocietyId"" = @SocietyId AND h.""FlatId"" = @FlatId
                    AND r.""Status"" = 'Active'
                    AND h.""EffectiveFrom"" <= @Today
                    AND (h.""EffectiveUntil"" IS NULL OR h.""EffectiveUntil"" >= @Today)",
                new
                {
                    SocietyId = societyId,
                    FlatId = flatId,
                    Today = DateTime.UtcNow.Date
                }, cancellationToken);
        }

        private async Task SendInvoiceEmailsAsync(
            IReadOnlyList<Recipient> recipients, InvoiceDetail invoice, byte[] pdf,
            CancellationToken cancellationToken)
        {
            var subject = "Maintenance Bill for " + invoice.SocietyName + ", " +
                invoice.FlatIdentifier + " from " +
                invoice.PeriodStartDate.ToString(
                    "dd MMMM yyyy", CultureInfo.InvariantCulture) + " - " +
                invoice.PeriodEndDate.ToString(
                    "dd MMMM yyyy", CultureInfo.InvariantCulture);
            foreach (var recipient in EmailRecipients(recipients))
            {
                var body = string.Join(Environment.NewLine,
                    "Dear " + recipient.FullName + ",",
                    "",
                    "Your maintenance bill for " + invoice.CycleName + " has been generated.",
                    "",
                    "Bill Details:",
                    "",
                    "Flat Number: " + invoice.FlatIdentifier,
                    "Bill Number: " + invoice.Id.ToString("D"),
                    "Bill Amount: ₹" + FormatAmount(invoice.Total),
                    "Due Date: " + invoice.DueDate.ToString(
                        "dd MMMM yyyy", CultureInfo.InvariantCulture),
                    "",
                    "Please find the maintenance bill attached for your reference. Kindly ensure payment before the due date.",
                    "",
                    "Regards,",
                    invoice.SocietyName,
                    "",
                    "This is an automated email. Please do not reply.");
                var content = new NotificationEmailContent(
                    subject, body,
                    new[]
                    {
                        new NotificationEmailAttachment(
                            "Maintenance-Bill-" + invoice.Id.ToString("D") + ".pdf",
                            "application/pdf", pdf)
                    });
                await SendEmailAsync(recipient.Email, content, cancellationToken);
            }
        }

        private async Task SendReceiptEmailsAsync(
            IReadOnlyList<Recipient> recipients, PaymentReceiptDetail receipt, byte[] pdf,
            CancellationToken cancellationToken)
        {
            foreach (var recipient in EmailRecipients(recipients))
            {
                var body = string.Join(Environment.NewLine,
                    "Dear " + recipient.FullName + ",",
                    "",
                    "Thank you! Your maintenance payment has been successfully received.",
                    "",
                    "Payment Details:",
                    "",
                    "- Flat Number: " + receipt.FlatIdentifier,
                    "- Receipt Number: " + receipt.Id.ToString("D"),
                    "- Payment Date: " + FormatPaymentDate(receipt.Date),
                    "- Amount Received: ₹" + FormatAmount(receipt.Amount),
                    "- Outstanding Balance: ₹" + FormatAmount(receipt.ResultingBalance),
                    "",
                    "Please find your payment receipt attached for your records.",
                    "",
                    "Regards,",
                    "",
                    "Managing Committee",
                    "",
                    receipt.SocietyName,
                    "",
                    "This is an automated email. Please do not reply.");
                var content = new NotificationEmailContent(
                    "Payment Receipt \u2013 Flat " + receipt.FlatIdentifier,
                    body,
                    new[]
                    {
                        new NotificationEmailAttachment(
                            "Payment-Receipt-" + receipt.Id.ToString("D") + ".pdf",
                            "application/pdf", pdf)
                    });
                await SendEmailAsync(recipient.Email, content, cancellationToken);
            }
        }

        private async Task SendEmailAsync(
            string address, NotificationEmailContent content,
            CancellationToken cancellationToken)
        {
            try
            {
                Trace.TraceInformation(
                    "Financial owner email dispatch started; address={0}.", address);
                await _email.SendToAddressAsync(address, content, cancellationToken);
            }
            catch (SmtpException exception)
            {
                Trace.TraceError(
                    "Financial notification email failed; address={0}; status={1}; message={2}.",
                    address, exception.StatusCode, exception.Message);
                throw;
            }
        }

        private static IReadOnlyList<Recipient> EmailRecipients(
            IReadOnlyList<Recipient> recipients)
        {
            return recipients
                .Where(item => !string.IsNullOrWhiteSpace(item.Email))
                .GroupBy(item => item.Email, StringComparer.OrdinalIgnoreCase)
                .Select(group => new Recipient
                {
                    Email = group.Key,
                    FullName = string.Join(", ", group
                        .Select(item => item.FullName)
                        .Where(item => !string.IsNullOrWhiteSpace(item))
                        .Distinct(StringComparer.Ordinal))
                }).ToList();
        }

        private static string FormatAmount(decimal amount)
        {
            return amount.ToString("N2", CultureInfo.GetCultureInfo("en-IN"));
        }

        private static string FormatAmount(string amount)
        {
            decimal value;
            return decimal.TryParse(amount, NumberStyles.Number,
                CultureInfo.InvariantCulture, out value)
                ? FormatAmount(value)
                : amount;
        }

        private static string FormatPaymentDate(string value)
        {
            DateTime date;
            return DateTime.TryParseExact(value, "yyyy-MM-dd",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out date)
                ? date.ToString("dd MMMM yyyy", CultureInfo.InvariantCulture)
                : value;
        }

        private sealed class Recipient
        {
            public string UserId { get; set; }
            public string Email { get; set; }
            public string FullName { get; set; }
        }
    }
}
