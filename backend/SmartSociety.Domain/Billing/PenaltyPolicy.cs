namespace SmartSociety.Domain.Billing;

public sealed class PenaltyPolicy
{
    public Guid Id { get; set; }
    public Guid SocietyId { get; set; }
    public decimal MonthlyAmount { get; set; }
    public decimal TaxRate { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveUntil { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public required string CreatedBy { get; set; }
}
