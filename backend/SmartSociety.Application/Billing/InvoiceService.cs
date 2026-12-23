using System.Text.Json;

namespace SmartSociety.Application.Billing;

public sealed record CollectionPage<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total);

public sealed record ChargeRuleRecord(
    Guid Id, string Name, string Category, string Basis, decimal Rate, decimal TaxRate,
    CivilDate EffectiveFrom, CivilDate? EffectiveUntil, Guid? FlatId, int Version,
    string InvoiceGroup, string Applicability, string QuantitySource);

public sealed record BillingCycleRecord(
    Guid Id, string Name, CivilDate StartDate, CivilDate EndDate, CivilDate DueDate);

public sealed record InvoiceLineRecord(
    Guid Id, string Category, string LineCategory, string RuleName, int RuleVersion, string Basis, decimal Quantity,
    decimal UnitRate, decimal Amount, decimal TaxRate, decimal TaxAmount);

public sealed record InvoiceSummary(
    Guid Id, Guid FlatId, string FlatIdentifier, Guid CycleId, string CycleName,
    CivilDate IssueDate, CivilDate DueDate, string Status, decimal Total, decimal OriginalOutstanding,
    decimal PenaltyDue, decimal TotalPayable, string Currency, string InvoiceGroup,
    PenaltyProjection Penalty);

public sealed record InvoiceDetail(
    Guid Id, Guid FlatId, string FlatIdentifier, IReadOnlyList<string> OwnerNames,
    string SocietyName, string SocietyAddress, Guid CycleId, string CycleName,
    CivilDate PeriodStartDate, CivilDate PeriodEndDate,
    CivilDate IssueDate, CivilDate DueDate, string Status, decimal Subtotal, decimal TaxTotal,
    decimal Total, decimal OriginalOutstanding, decimal PenaltyDue, decimal TotalPayable,
    string Currency, string AmountInWords, string InvoiceGroup, PenaltyProjection Penalty,
    IReadOnlyList<InvoiceLineRecord> Lines);

public sealed record InvoiceGenerationItem(
    Guid FlatId, string? FlatIdentifier, string Status, string? Reason, Guid? InvoiceId);

public sealed record InvoiceGenerationResult(
    IReadOnlyList<InvoiceGenerationItem> Items, int Created, int Skipped, int Failed);

public sealed record InvoiceListFilter(
    Guid? CycleId, Guid? FlatId, string? InvoiceGroup, int? IssueMonth, int? IssueYear,
    CivilDate FromDate, string? Status, int Page, int PageSize);

public sealed record CreateChargeRule(
    string Name, string Category, string Basis, decimal Rate, decimal TaxRate,
    CivilDate EffectiveFrom, CivilDate? EffectiveUntil, Guid? FlatId,
    string InvoiceGroup, string Applicability, string QuantitySource);

public sealed record CreateBillingCycle(
    string Name, CivilDate StartDate, CivilDate EndDate, CivilDate DueDate);

public sealed class BillingValidationException(string message) : InvalidOperationException(message);

public interface IInvoiceService
{
    Task<CollectionPage<ChargeRuleRecord>> ListChargeRulesAsync(
        Guid societyId, int page, int pageSize, CancellationToken cancellationToken);
    Task<ChargeRuleRecord> CreateChargeRuleAsync(
        string actorId, string traceId, Guid societyId, CreateChargeRule request,
        CancellationToken cancellationToken);
    Task<CollectionPage<BillingCycleRecord>> ListBillingCyclesAsync(
        Guid societyId, int page, int pageSize, CancellationToken cancellationToken);
    Task<BillingCycleRecord> CreateBillingCycleAsync(
        string actorId, string traceId, Guid societyId, CreateBillingCycle request,
        CancellationToken cancellationToken);
    Task<InvoiceDetail?> GetInvoiceAsync(
        Guid societyId, Guid invoiceId, CancellationToken cancellationToken);
    Task<CollectionPage<InvoiceSummary>> ListInvoicesAsync(
        string userId, IReadOnlyList<string> roles, Guid societyId, InvoiceListFilter filter,
        CancellationToken cancellationToken);
    Task<byte[]?> GetInvoicePdfAsync(Guid societyId, Guid invoiceId, CancellationToken cancellationToken);
    Task<InvoiceGenerationResult> GenerateAsync(
        string actorId, string traceId, Guid societyId, Guid cycleId, string invoiceGroup,
        IReadOnlyList<Guid> flatIds,
        CancellationToken cancellationToken);
}

public static class InvoiceJson
{
    public static string Serialize(InvoiceGenerationResult result) =>
        JsonSerializer.Serialize(result, JsonOptions);

    internal static JsonSerializerOptions JsonOptions { get; } = new(JsonSerializerDefaults.Web);
}
