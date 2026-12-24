using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using QRCoder;
using SmartSociety.Application.Billing;
using SmartSociety.Application.Finance;
using SmartSociety.Application.Infrastructure;
using SmartSociety.Domain.Billing;
using SmartSociety.Infrastructure.Persistence;
using SmartSociety.Infrastructure.Finance;

namespace SmartSociety.Infrastructure.Billing;

public sealed class InvoicePaymentRequestService(
    SocietyDbContext db, IConfiguration configuration, IPenaltyCalculator penalties,
    IClock clock, BillingWorkflows workflows)
    : IInvoicePaymentRequestService
{
    public async Task<InvoicePaymentRequestAvailability> EnsureCurrentAsync(
        Guid societyId, InvoiceDetail invoice, CancellationToken cancellationToken)
    {
        var persistedInvoice = await db.Invoices.AsNoTracking().SingleOrDefaultAsync(item =>
                item.Id == invoice.Id && item.SocietyId == societyId &&
                item.FlatId == invoice.FlatId, cancellationToken);
        if (persistedInvoice is null)
            throw new BillingValidationException("The invoice does not belong to this society.");

        if (!invoice.Currency.Equals("INR", StringComparison.OrdinalIgnoreCase))
            throw new BillingValidationException("Only INR invoices can use UPI payment requests.");

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await LockAsync(FinancialLockResource.Flat(invoice.FlatId), cancellationToken);
        await LockAsync(FinancialLockResource.PaymentRequest(societyId, invoice.Id), cancellationToken);
        persistedInvoice = await db.Invoices.AsNoTracking().SingleAsync(item =>
            item.Id == invoice.Id && item.SocietyId == societyId, cancellationToken);
        var amount = await OutstandingAsync(societyId, invoice.Id, cancellationToken) +
            (await penalties.ProjectAsync(
                societyId, invoice.Id, IndiaToday(), cancellationToken)).Due;
        workflows.ValidateCurrencyPrecision(amount);

        var current = await db.InvoicePaymentRequests.SingleOrDefaultAsync(
            item => item.SocietyId == societyId && item.InvoiceId == invoice.Id &&
                item.IsCurrent, cancellationToken);
        var now = clock.UtcNow;
        var eligible = persistedInvoice.Status is not InvoiceStatus.Cancelled and not InvoiceStatus.Paid &&
            amount > 0;
        if (!eligible)
        {
            Supersede(current, now);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new InvoicePaymentRequestAvailability(false, "invoice-not-payable", null);
        }

        var configuredVpa = configuration[$"Payments:Upi:Societies:{societyId:D}:Vpa"]?.Trim();
        if (string.IsNullOrEmpty(configuredVpa))
        {
            Supersede(current, now);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new InvoicePaymentRequestAvailability(false, "vpa-not-configured", null);
        }
        if (!workflows.IsValidVpa(configuredVpa))
        {
            Supersede(current, now);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new InvoicePaymentRequestAvailability(false, "vpa-invalid", null);
        }

        if (current is not null &&
            current.Amount == amount &&
            current.Currency == invoice.Currency &&
            current.RecipientVpa == configuredVpa)
        {
            await transaction.CommitAsync(cancellationToken);
            return Available(current, invoice.SocietyName);
        }

        Supersede(current, now);
        var request = new InvoicePaymentRequest
        {
            Id = Guid.NewGuid(),
            SocietyId = societyId,
            InvoiceId = invoice.Id,
            Reference = $"SH{Guid.NewGuid():N}",
            Amount = amount,
            Currency = "INR",
            RecipientVpa = configuredVpa,
            IsCurrent = true,
            CreatedAt = now
        };
        db.InvoicePaymentRequests.Add(request);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Available(request, invoice.SocietyName);
    }

    public async Task<InvoicePaymentReferenceRecord?> GetByReferenceAsync(
        Guid societyId, string reference, CancellationToken cancellationToken)
    {
        var request = await db.InvoicePaymentRequests.AsNoTracking().SingleOrDefaultAsync(
            item => item.SocietyId == societyId && item.Reference == reference &&
                EF.Functions.DataLength(item.Reference) == EF.Functions.DataLength(reference),
            cancellationToken);
        if (request is null)
            return null;

        var flatId = await db.Invoices.AsNoTracking()
            .Where(item => item.Id == request.InvoiceId && item.SocietyId == societyId)
            .Select(item => item.FlatId)
            .SingleAsync(cancellationToken);
        return new InvoicePaymentReferenceRecord(
            request.Id, request.InvoiceId, flatId, request.Reference,
            workflows.FormatAmount(request.Amount), request.Currency, request.RecipientVpa,
            request.IsCurrent, request.CreatedAt);
    }

    private InvoicePaymentRequestAvailability Available(
        InvoicePaymentRequest request, string societyName)
    {
        var amount = workflows.FormatAmount(request.Amount);
        var uri = workflows.BuildPaymentUri(
            request.RecipientVpa, societyName, amount, request.Reference, request.InvoiceId);
        using var qrData = QRCodeGenerator.GenerateQrCode(uri, QRCodeGenerator.ECCLevel.M);
        using var svg = new SvgQRCode(qrData);
        return new InvoicePaymentRequestAvailability(
            true, null,
            new InvoicePaymentRequestRecord(
                request.Id, request.InvoiceId, request.Reference, amount, request.Currency,
                request.RecipientVpa, uri, svg.GetGraphic(8)));
    }

    private async Task<decimal> OutstandingAsync(
        Guid societyId, Guid invoiceId, CancellationToken cancellationToken)
    {
        var original = await db.InvoiceLines.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.InvoiceId == invoiceId)
            .SumAsync(item => item.Amount + item.TaxAmount, cancellationToken);
        var allocations = await db.PaymentAllocations.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.InvoiceId == invoiceId)
            .SumAsync(item => item.Amount, cancellationToken);
        var reversals = await db.FinancialAdjustmentAllocations.AsNoTracking()
            .Where(item => item.SocietyId == societyId && item.InvoiceId == invoiceId)
            .SumAsync(item => item.Amount, cancellationToken);
        return decimal.Max(0, original - allocations - reversals);
    }

    private CivilDate IndiaToday() => clock.IndiaToday();

    private static void Supersede(InvoicePaymentRequest? request, DateTimeOffset now)
    {
        if (request is null)
            return;
        request.IsCurrent = false;
        request.SupersededAt = now;
    }

    private Task LockAsync(string key, CancellationToken cancellationToken) =>
        SqlServerFinancialLocks.AcquireAsync(db, key, cancellationToken);
}
