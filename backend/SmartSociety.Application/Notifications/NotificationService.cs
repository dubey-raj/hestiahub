namespace SmartSociety.Application.Notifications;

public sealed record NotificationRecord(
    Guid Id, Guid SocietyId, string EventType, Guid? RelatedInvoiceId, string Title,
    string Message, string DeliveryState, DateTimeOffset CreatedAt, DateTimeOffset? ReadAt);

public sealed record NotificationPage(
    IReadOnlyList<NotificationRecord> Items, int Page, int PageSize, int Total, int UnreadCount);

public sealed record EmailDeliveryFailureRecord(
    Guid Id, Guid NotificationId, string RecipientUserId, string EventType,
    string Reason, DateTimeOffset OccurredAt);

public sealed record EmailDeliveryFailurePage(
    IReadOnlyList<EmailDeliveryFailureRecord> Items, int Page, int PageSize, int Total);

public sealed record NotificationEmailAttachment(
    string FileName, string ContentType, byte[] Content);

public sealed record NotificationEmailContent(
    string Subject, string Body, IReadOnlyList<NotificationEmailAttachment> Attachments);

public interface INotificationService
{
    Task<NotificationPage> ListForUserAsync(
        string recipientUserId, int page, int pageSize, CancellationToken cancellationToken);
    Task<bool> MarkAsReadForUserAsync(
        string recipientUserId, Guid notificationId, CancellationToken cancellationToken);
    Task<int> MarkAllAsReadForUserAsync(
        string recipientUserId, CancellationToken cancellationToken);
    Task<bool> DeleteReadForUserAsync(
        string recipientUserId, Guid notificationId, CancellationToken cancellationToken);
    Task DeliverInAppAsync(
        Guid societyId, IReadOnlyList<string> recipientUserIds, string eventType,
        Guid? relatedInvoiceId, Guid? relatedPaymentId, string title, string message,
        IReadOnlyDictionary<string, NotificationEmailContent> emailContentByRecipient,
        CancellationToken cancellationToken);
    Task<EmailDeliveryFailurePage> ListEmailFailuresAsync(
        Guid societyId, int page, int pageSize, CancellationToken cancellationToken);
}

public interface IEmailNotificationSender
{
    Task SendAsync(
        Guid societyId, Guid notificationId, string recipientUserId, string eventType,
        NotificationEmailContent content, CancellationToken cancellationToken);
}
