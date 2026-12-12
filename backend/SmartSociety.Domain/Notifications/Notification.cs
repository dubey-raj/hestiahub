namespace SmartSociety.Domain.Notifications;

public enum NotificationChannel
{
    InApp = 1
}

public enum NotificationDeliveryState
{
    Pending = 1,
    Delivered = 2,
    Read = 3
}

public sealed class Notification
{
    public Guid Id { get; set; }
    public Guid SocietyId { get; set; }
    public required string RecipientUserId { get; set; }
    public required string EventType { get; set; }
    public Guid? RelatedInvoiceId { get; set; }
    public Guid? RelatedPaymentId { get; set; }
    public required string Title { get; set; }
    public required string Message { get; set; }
    public NotificationChannel Channel { get; set; }
    public NotificationDeliveryState DeliveryState { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ReadAt { get; set; }
}
