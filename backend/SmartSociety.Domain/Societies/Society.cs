namespace SmartSociety.Domain.Societies;

public sealed class Society
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public required string Prefix { get; set; }
    public required string PrefixNormalized { get; set; }
    public required string Address { get; set; }
    public required string FinancialYearDefinition { get; set; }
    public required string Status { get; set; }
}
