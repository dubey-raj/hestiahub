namespace SmartSociety.Domain.Billing;

public sealed class PenaltyPolicy
{
    public Guid Id { get; set; }
    public Guid SocietyId { get; set; }
    public decimal MonthlyAmount { get; set; }
    public decimal TaxRate { get; set; }
    public CivilDate EffectiveFrom { get; set; }
    public CivilDate? EffectiveUntil { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public required string CreatedBy { get; set; }
}
