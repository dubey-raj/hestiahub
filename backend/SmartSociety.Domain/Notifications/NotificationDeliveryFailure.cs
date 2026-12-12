namespace SmartSociety.Domain.Notifications;

public sealed class NotificationDeliveryFailure
{
    public Guid Id { get; set; }
    public Guid SocietyId { get; set; }
    public Guid NotificationId { get; set; }
    public required string RecipientUserId { get; set; }
    public required string EventType { get; set; }
    public required string Reason { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
}
