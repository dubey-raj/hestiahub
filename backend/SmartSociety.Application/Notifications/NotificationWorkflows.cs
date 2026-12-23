using SmartSociety.Application.Finance;
using SmartSociety.Application.Infrastructure;
using SmartSociety.Domain.Notifications;

namespace SmartSociety.Application.Notifications;

public sealed class NotificationWorkflows(IClock clock)
{
    public DateTimeOffset Now => clock.UtcNow;

    public bool ShouldMarkAsRead(DateTimeOffset? readAt) =>
        readAt is null;

    public bool CanDeleteRead(DateTimeOffset? readAt) =>
        readAt is not null;

    public void ValidateList(string recipientUserId, int page, int pageSize)
    {
        ValidateRecipient(recipientUserId);
        ValidatePage(page, pageSize);
    }

    public void ValidateRecipient(string recipientUserId)
    {
        if (string.IsNullOrWhiteSpace(recipientUserId))
        {
            throw new ArgumentException(
                "A recipient user identifier is required.",
                nameof(recipientUserId));
        }
    }

    public void ValidateTransition(
        string recipientUserId, Guid notificationId)
    {
        if (string.IsNullOrWhiteSpace(recipientUserId))
        {
            throw new ArgumentException(
                "A recipient user identifier is required.",
                nameof(recipientUserId));
        }
        if (notificationId == Guid.Empty)
        {
            throw new ArgumentException(
                "A notification identifier is required.",
                nameof(notificationId));
        }
    }

    public IReadOnlyList<Notification> CreateInApp(
        Guid societyId,
        IEnumerable<string> recipientUserIds,
        string eventType,
        Guid? relatedInvoiceId,
        Guid? relatedPaymentId,
        string title,
        string message)
    {
        if (recipientUserIds is null)
        {
            throw new ArgumentNullException(nameof(recipientUserIds));
        }
        if (string.IsNullOrWhiteSpace(eventType))
        {
            throw new ArgumentException(
                "An event type is required.", nameof(eventType));
        }
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException(
                "A notification title is required.", nameof(title));
        }
        if (string.IsNullOrWhiteSpace(message))
        {
            throw new ArgumentException(
                "A notification message is required.", nameof(message));
        }

        var now = clock.UtcNow;
        return recipientUserIds
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.Ordinal)
            .Select(recipient => new Notification
            {
                Id = Guid.NewGuid(),
                SocietyId = societyId,
                RecipientUserId = recipient,
                EventType = eventType,
                RelatedInvoiceId = relatedInvoiceId,
                RelatedPaymentId = relatedPaymentId,
                Title = title,
                Message = message,
                Channel = NotificationChannel.InApp,
                DeliveryState = NotificationDeliveryState.Delivered,
                CreatedAt = now
            }).ToList();
    }

    public void ValidateDelivery(
        IReadOnlyList<string> recipientUserIds,
        IReadOnlyDictionary<string, NotificationEmailContent>
            emailContentByRecipient,
        string eventType,
        string title,
        string message)
    {
        if (recipientUserIds is null)
        {
            throw new ArgumentNullException(nameof(recipientUserIds));
        }
        ValidateEmailDispatch(emailContentByRecipient);
        if (string.IsNullOrWhiteSpace(eventType))
        {
            throw new ArgumentException(
                "An event type is required.", nameof(eventType));
        }
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException(
                "A notification title is required.", nameof(title));
        }
        if (string.IsNullOrWhiteSpace(message))
        {
            throw new ArgumentException(
                "A notification message is required.", nameof(message));
        }
    }

    public void ValidateEmailDispatch(
        IReadOnlyDictionary<string, NotificationEmailContent>
            emailContentByRecipient)
    {
        if (emailContentByRecipient is null)
        {
            throw new ArgumentNullException(
                nameof(emailContentByRecipient));
        }
    }

    public bool ShouldDispatch(FinancialSubmissionResult result) =>
        result.Disposition == FinancialSubmissionDisposition.Committed &&
        result.Outcome?.JsonBody is not null;

    public void ValidatePage(int page, int pageSize)
    {
        if (page < 1 || pageSize is < 1 or > 100)
        {
            throw new InvalidOperationException("Invalid pagination.");
        }
    }
}
