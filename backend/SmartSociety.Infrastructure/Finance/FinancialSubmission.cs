namespace SmartSociety.Infrastructure.Finance;

public sealed class FinancialSubmission
{
    public Guid Id { get; set; }
    public Guid SocietyId { get; set; }
    public required string ActorId { get; set; }
    public required string Operation { get; set; }
    public required string SubmissionIdentifier { get; set; }
    public required string RequestFingerprint { get; set; }
    public int? OutcomeStatusCode { get; set; }
    public string? OutcomeBody { get; set; }
}
