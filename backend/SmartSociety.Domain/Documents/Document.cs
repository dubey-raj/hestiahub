namespace SmartSociety.Domain.Documents;

public sealed class Document
{
    public Guid Id { get; set; }
    public Guid SocietyId { get; set; }
    public required string OwnerType { get; set; }
    public Guid OwnerId { get; set; }
    public required string FileName { get; set; }
    public required string MediaType { get; set; }
    public long Size { get; set; }
    public required string StorageName { get; set; }
    public required string UploadedBy { get; set; }
    public DateTimeOffset UploadedAt { get; set; }
}
