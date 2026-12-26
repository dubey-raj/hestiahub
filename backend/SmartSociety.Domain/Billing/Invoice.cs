namespace SmartSociety.Domain.Billing;

public enum ChargeBasis
{
    Fixed = 1,
    Area = 2
}

public enum ChargeApplicability
{
    All = 1,
    OwnerOccupied = 2,
    TenantOccupied = 3,
    Vacant = 4,
    SharedParking = 5
}

public enum ChargeQuantitySource
{
    Fixed = 1,
    FlatArea = 2,
    ParkingAllocation = 3,
    ResidentCount = 4
}

public sealed class ChargeRule
{
    public Guid Id { get; set; }
    public Guid SocietyId { get; set; }
    public Guid? FlatId { get; set; }
    public required string Name { get; set; }
    public required string Category { get; set; }
    public ChargeBasis Basis { get; set; }
    public decimal Rate { get; set; }
    public decimal TaxRate { get; set; }
    public required string InvoiceGroup { get; set; }
    public ChargeApplicability Applicability { get; set; }
    public ChargeQuantitySource QuantitySource { get; set; }
    public CivilDate EffectiveFrom { get; set; }
    public CivilDate? EffectiveUntil { get; set; }
    public int Version { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public required string CreatedBy { get; set; }
}

public sealed class BillingCycle
{
    public Guid Id { get; set; }
    public Guid SocietyId { get; set; }
    public required string Name { get; set; }
    public CivilDate StartDate { get; set; }
    public CivilDate EndDate { get; set; }
    public CivilDate DueDate { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public required string CreatedBy { get; set; }
}

public enum InvoiceStatus
{
    Issued = 1,
    PartiallyPaid = 2,
    Paid = 3,
    Cancelled = 4
}

public enum InvoiceLineCategory
{
    Original = 1,
    Penalty = 2
}

public sealed class Invoice
{
    public Guid Id { get; set; }
    public Guid SocietyId { get; set; }
    public Guid FlatId { get; set; }
    public Guid CycleId { get; set; }
    public required string InvoiceGroup { get; set; }
    public CivilDate IssueDate { get; set; }
    public CivilDate DueDate { get; set; }
    public InvoiceStatus Status { get; set; }
    public decimal Subtotal { get; set; }
    public decimal TaxTotal { get; set; }
    public decimal Total { get; set; }
    public required string Currency { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public required string CreatedBy { get; set; }
    public InvoiceRecipientType RecipientType { get; set; }
    public required string RecipientName { get; set; }
    public Guid? RecipientPersonProfileId { get; set; }
    public Guid? RecipientAssignmentId { get; set; }
    public DateTimeOffset RecipientResolvedAt { get; set; }
}

public enum InvoiceRecipientType
{
    Person = 1,
    Society = 2
}

public sealed class InvoiceLine
{
    public Guid Id { get; set; }
    public Guid SocietyId { get; set; }
    public Guid InvoiceId { get; set; }
    public Guid RuleId { get; set; }
    public required string Category { get; set; }
    public InvoiceLineCategory LineCategory { get; set; }
    public required string RuleName { get; set; }
    public int RuleVersion { get; set; }
    public ChargeBasis Basis { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitRate { get; set; }
    public decimal Amount { get; set; }
    public decimal TaxRate { get; set; }
    public decimal TaxAmount { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
