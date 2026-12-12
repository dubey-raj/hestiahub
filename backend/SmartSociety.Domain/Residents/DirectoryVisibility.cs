namespace SmartSociety.Domain.Residents;

public sealed class DirectoryVisibility
{
    public Guid Id { get; set; }
    public Guid SocietyId { get; set; }
    public required string Subject { get; set; }
    public required string PermittedField { get; set; }
    public required string AudienceRole { get; set; }
}
