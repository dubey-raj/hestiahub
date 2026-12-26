using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Globalization;
using SmartSociety.Application.Billing;
using SmartSociety.Application.Infrastructure;
using SmartSociety.Application.Notifications;
using SmartSociety.Application.Payments;
using SmartSociety.Domain.Notifications;
using SmartSociety.Domain.Residents;
using SmartSociety.Infrastructure.Persistence;

namespace SmartSociety.Infrastructure.Notifications;

public sealed class NotificationService(
    SocietyDbContext db, IEmailNotificationSender email, IClock clock,
    ILogger<NotificationService> logger, NotificationWorkflows workflows)
    : INotificationService
{
    public async Task<NotificationPage> ListForUserAsync(
        string recipientUserId, int page, int pageSize,
        CancellationToken cancellationToken)
    {
        workflows.ValidateList(recipientUserId, page, pageSize);
        var query = db.Notifications.AsNoTracking()
            .Where(item => item.RecipientUserId == recipientUserId);
        var total = await query.CountAsync(cancellationToken);
        var unreadCount = await query.CountAsync(
            item => item.ReadAt == null, cancellationToken);
        var items = await query.OrderByDescending(item => item.CreatedAt).ThenBy(item => item.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(item => new NotificationRecord(
                item.Id, item.SocietyId, item.EventType, item.RelatedInvoiceId, item.Title,
                item.Message, item.DeliveryState.ToString(), item.CreatedAt, item.ReadAt))
            .ToListAsync(cancellationToken);
        return new NotificationPage(items, page, pageSize, total, unreadCount);
    }

    public async Task<bool> MarkAsReadForUserAsync(
        string recipientUserId, Guid notificationId, CancellationToken cancellationToken)
    {
        workflows.ValidateTransition(recipientUserId, notificationId);

        var notification = await db.Notifications.SingleOrDefaultAsync(
            item => item.Id == notificationId && item.RecipientUserId == recipientUserId,
            cancellationToken);
        if (notification is null)
            return false;
        if (workflows.ShouldMarkAsRead(notification.ReadAt))
        {
            notification.ReadAt = clock.UtcNow;
            notification.DeliveryState = NotificationDeliveryState.Read;
            await db.SaveChangesAsync(cancellationToken);
        }
        return true;
    }

    public async Task<int> MarkAllAsReadForUserAsync(
        string recipientUserId, CancellationToken cancellationToken)
    {
        workflows.ValidateRecipient(recipientUserId);
        var readAt = clock.UtcNow;
        return await db.Notifications
            .Where(item => item.RecipientUserId == recipientUserId && item.ReadAt == null)
            .ExecuteUpdateAsync(updates => updates
                .SetProperty(item => item.ReadAt, readAt)
                .SetProperty(item => item.DeliveryState, NotificationDeliveryState.Read),
                cancellationToken);
    }

    public async Task<bool> DeleteReadForUserAsync(
        string recipientUserId, Guid notificationId, CancellationToken cancellationToken)
    {
        workflows.ValidateTransition(recipientUserId, notificationId);

        var readAt = await db.Notifications.AsNoTracking()
            .Where(item =>
                item.Id == notificationId &&
                item.RecipientUserId == recipientUserId)
            .Select(item => item.ReadAt)
            .SingleOrDefaultAsync(cancellationToken);
        if (!workflows.CanDeleteRead(readAt))
            return false;
        var deleted = await db.Notifications
            .Where(item => item.Id == notificationId &&
                item.RecipientUserId == recipientUserId && item.ReadAt != null)
            .ExecuteDeleteAsync(cancellationToken);
        return deleted > 0;
    }

    public async Task DeliverInAppAsync(
        Guid societyId, IReadOnlyList<string> recipientUserIds, string eventType,
        Guid? relatedInvoiceId, Guid? relatedPaymentId, string title, string message,
        IReadOnlyDictionary<string, NotificationEmailContent> emailContentByRecipient,
        CancellationToken cancellationToken)
    {
        workflows.ValidateDelivery(
            recipientUserIds,
            emailContentByRecipient,
            eventType,
            title,
            message);
        var notifications = workflows.CreateInApp(
            societyId,
            recipientUserIds,
            eventType,
            relatedInvoiceId,
            relatedPaymentId,
            title,
            message);
        db.Notifications.AddRange(notifications);
        await db.SaveChangesAsync(cancellationToken);
        foreach (var notification in notifications)
        {
            if (!emailContentByRecipient.TryGetValue(
                    notification.RecipientUserId, out var emailContent))
            {
                StageFailure(
                    societyId, notification.Id, notification.RecipientUserId, eventType,
                    "Email content could not be prepared for the recipient.");
                continue;
            }
            try
            {
                await email.SendAsync(
                    societyId, notification.Id, notification.RecipientUserId, eventType,
                    emailContent, cancellationToken);
            }
            catch (Exception exception)
            {
                StageFailure(
                    societyId, notification.Id, notification.RecipientUserId, eventType,
                    "Email delivery failed.");
                logger.LogError(exception,
                    "Email notification delivery failed for event {EventType}.", eventType);
            }
        }
    }

    public async Task<EmailDeliveryFailurePage> ListEmailFailuresAsync(
        Guid societyId, int page, int pageSize, CancellationToken cancellationToken)
    {
        workflows.ValidatePage(page, pageSize);
        var query = db.NotificationDeliveryFailures.AsNoTracking()
            .Where(item => item.SocietyId == societyId);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(item => item.OccurredAt).ThenBy(item => item.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(item => new EmailDeliveryFailureRecord(
                item.Id, item.NotificationId, item.RecipientUserId, item.EventType,
                item.Reason, item.OccurredAt))
            .ToListAsync(cancellationToken);
        return new EmailDeliveryFailurePage(items, page, pageSize, total);
    }

    private void StageFailure(
        Guid societyId, Guid notificationId, string recipientUserId, string eventType, string reason)
    {
        db.NotificationDeliveryFailures.Add(new NotificationDeliveryFailure
        {
            Id = Guid.NewGuid(),
            SocietyId = societyId,
            NotificationId = notificationId,
            RecipientUserId = recipientUserId,
            EventType = eventType,
            Reason = reason,
            OccurredAt = clock.UtcNow
        });
    }
}

public sealed class PaymentNotifications(
    SocietyDbContext db, INotificationService notifications, IClock clock)
    : IPaymentNotifications
{
    public async Task SendRecordedAsync(
        Guid societyId, PaymentReceiptDetail receipt, byte[] receiptPdf,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        ArgumentNullException.ThrowIfNull(receiptPdf);
        var today = clock.IndiaToday();
        var recipientRows = await (
            from assignment in db.HouseholdAssignments
            join resident in db.Residents on new { ResidentId = assignment.PersonProfileId, assignment.SocietyId }
                equals new { ResidentId = resident.Id, resident.SocietyId }
            where assignment.SocietyId == societyId && assignment.FlatId == receipt.FlatId &&
                assignment.EffectiveFrom <= today &&
                (assignment.EffectiveUntil == null || assignment.EffectiveUntil >= today) &&
                resident.UserId != null && resident.Status == ResidentStatus.Active
            select new { UserId = resident.UserId!, resident.FullName })
            .ToListAsync(cancellationToken);
        var recipients = recipientRows.GroupBy(item => item.UserId, StringComparer.Ordinal)
            .Select(group => new
            {
                UserId = group.Key,
                OwnerName = string.Join(", ", group.Select(item => item.FullName)
                    .Distinct(StringComparer.Ordinal))
            }).ToList();
        if (recipients.Count == 0)
            return;
        var paymentDate = CivilDate.ParseExact(
            receipt.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture)
            .ToString("dd MMMM yyyy", CultureInfo.InvariantCulture);
        var attachments = new[]
        {
            new NotificationEmailAttachment(
                $"Payment-Receipt-{receipt.Id:D}.pdf", "application/pdf", receiptPdf)
        };
        var emailContentByRecipient = recipients.ToDictionary(
            item => item.UserId,
            item => new NotificationEmailContent(
                $"Maintenance Payment Receipt – Flat {receipt.FlatIdentifier}",
                string.Join(Environment.NewLine,
                [
                    $"Dear {item.OwnerName},",
                    "",
                    "Thank you! Your maintenance payment has been successfully received.",
                    "",
                    "Payment Details:",
                    "",
                    $"- Flat Number: {receipt.FlatIdentifier}",
                    $"- Receipt Number: {receipt.Id:D}",
                    $"- Payment Date: {paymentDate}",
                    $"- Amount Received: ₹{receipt.Amount}",
                    $"- Outstanding Balance: ₹{receipt.ResultingBalance}",
                    "",
                    "Please find your payment receipt attached for your records.",
                    "",
                    "Regards,",
                    "",
                    "Managing Committee",
                    "",
                    receipt.SocietyName,
                    "",
                    "This is an automated email. Please do not reply."
                ]),
                attachments),
            StringComparer.Ordinal);
        await notifications.DeliverInAppAsync(
            societyId, recipients.Select(item => item.UserId).ToList(),
            "PaymentRecorded", null, receipt.Id, "Payment recorded",
            $"Your payment of INR {receipt.Amount} was recorded. " +
                $"Outstanding balance: INR {receipt.ResultingBalance}.",
            emailContentByRecipient, cancellationToken);
    }
}

public sealed class InvoiceNotifications(
    SocietyDbContext db, INotificationService notifications)
    : IInvoiceNotifications
{
    public async Task SendIssuedAsync(
        Guid societyId, InvoiceDetail invoice, byte[] invoicePdf,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(invoice);
        ArgumentNullException.ThrowIfNull(invoicePdf);
        var recipientRows = await (
            from assignment in db.HouseholdAssignments
            join resident in db.Residents on new { ResidentId = assignment.PersonProfileId, assignment.SocietyId }
                equals new { ResidentId = resident.Id, resident.SocietyId }
            where assignment.SocietyId == societyId && assignment.FlatId == invoice.FlatId &&
                assignment.EffectiveFrom <= invoice.IssueDate &&
                (assignment.EffectiveUntil == null || assignment.EffectiveUntil >= invoice.IssueDate) &&
                resident.UserId != null && resident.Status == ResidentStatus.Active
            select new { UserId = resident.UserId!, resident.FullName })
            .ToListAsync(cancellationToken);
        var recipients = recipientRows.GroupBy(item => item.UserId, StringComparer.Ordinal)
            .Select(group => new
            {
                UserId = group.Key,
                OwnerName = string.Join(", ", group.Select(item => item.FullName)
                    .Distinct(StringComparer.Ordinal))
            }).ToList();
        if (recipients.Count == 0)
            return;
        var dueDate = invoice.DueDate.ToString("dd MMMM yyyy", CultureInfo.InvariantCulture);
        var attachments = new[]
        {
            new NotificationEmailAttachment(
                $"Maintenance-Bill-{invoice.Id:D}.pdf", "application/pdf", invoicePdf)
        };
        var emailContentByRecipient = recipients.ToDictionary(
            item => item.UserId,
            item => new NotificationEmailContent(
                $"Maintenance Bill – {invoice.CycleName} | Flat {invoice.FlatIdentifier}",
                string.Join(Environment.NewLine,
                [
                    $"Dear {item.OwnerName},",
                    "",
                    $"Your maintenance bill for {invoice.CycleName} has been generated.",
                    "",
                    "Bill Details:",
                    "",
                    $"- Flat Number: {invoice.FlatIdentifier}",
                    $"- Bill Number: {invoice.Id:D}",
                    $"- Bill Amount: ₹{invoice.Total.ToString("N2", CultureInfo.GetCultureInfo("en-IN"))}",
                    $"- Due Date: {dueDate}",
                    "",
                    "Please find the maintenance bill attached for your reference. Kindly ensure payment before the due date.",
                    "",
                    "Regards,",
                    "",
                    "Managing Committee",
                    "",
                    invoice.SocietyName,
                    "",
                    "This is an automated email. Please do not reply."
                ]),
                attachments),
            StringComparer.Ordinal);
        await notifications.DeliverInAppAsync(
            societyId, recipients.Select(item => item.UserId).ToList(),
            "InvoiceIssued", invoice.Id, null, "Maintenance invoice issued",
            $"Your invoice for {invoice.CycleName} is INR {invoice.Total:0.00}.",
            emailContentByRecipient, cancellationToken);
    }
}
