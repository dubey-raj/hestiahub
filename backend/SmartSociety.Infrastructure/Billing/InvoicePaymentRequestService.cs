using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using QRCoder;
using SmartSociety.Application.Billing;
using SmartSociety.Domain.Billing;
using SmartSociety.Infrastructure.Persistence;

namespace SmartSociety.Infrastructure.Billing;

public sealed class InvoicePaymentRequestService(
    SocietyDbContext db, IConfiguration configuration, IPenaltyCalculator penalties,
    TimeProvider timeProvider)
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
        await LockAsync($"financial-flat:{invoice.FlatId:D}", cancellationToken);
        await LockAsync($"upi-request:{societyId:D}:{invoice.Id:D}", cancellationToken);
        persistedInvoice = await db.Invoices.AsNoTracking().SingleAsync(item =>
            item.Id == invoice.Id && item.SocietyId == societyId, cancellationToken);
        var amount = await OutstandingAsync(societyId, invoice.Id, cancellationToken) +
            (await penalties.ProjectAsync(
                societyId, invoice.Id, IndiaToday(), cancellationToken)).Due;
        if (amount > 0 &&
            decimal.Round(amount, 2, MidpointRounding.AwayFromZero) != amount)
            throw new BillingValidationException("The invoice amount is not in paise precision.");

        var current = await db.InvoicePaymentRequests.SingleOrDefaultAsync(
            item => item.SocietyId == societyId && item.InvoiceId == invoice.Id &&
                item.IsCurrent, cancellationToken);
        var now = timeProvider.GetUtcNow();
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
        if (!IsValidVpa(configuredVpa))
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
            item => item.SocietyId == societyId && item.Reference == reference,
            cancellationToken);
        if (request is null)
            return null;

        var flatId = await db.Invoices.AsNoTracking()
            .Where(item => item.Id == request.InvoiceId && item.SocietyId == societyId)
            .Select(item => item.FlatId)
            .SingleAsync(cancellationToken);
        return new InvoicePaymentReferenceRecord(
            request.Id, request.InvoiceId, flatId, request.Reference,
            FormatAmount(request.Amount), request.Currency, request.RecipientVpa,
            request.IsCurrent, request.CreatedAt);
    }

    private static InvoicePaymentRequestAvailability Available(
        InvoicePaymentRequest request, string societyName)
    {
        var amount = FormatAmount(request.Amount);
        var uri = BuildPaymentUri(
            request.RecipientVpa, societyName, amount, request.Reference, request.InvoiceId);
        using var qrData = QRCodeGenerator.GenerateQrCode(uri, QRCodeGenerator.ECCLevel.M);
        using var svg = new SvgQRCode(qrData);
        return new InvoicePaymentRequestAvailability(
            true, null,
            new InvoicePaymentRequestRecord(
                request.Id, request.InvoiceId, request.Reference, amount, request.Currency,
                request.RecipientVpa, uri, svg.GetGraphic(8)));
    }

    private static string BuildPaymentUri(
        string vpa, string societyName, string amount, string reference, Guid invoiceId)
    {
        var parameters = new[]
        {
            ("pa", vpa),
            ("pn", societyName),
            ("am", amount),
            ("cu", "INR"),
            ("tr", reference),
            ("tn", $"Invoice {invoiceId:D}")
        };
        return "upi://pay?" + string.Join("&", parameters.Select(item =>
            $"{Uri.EscapeDataString(item.Item1)}={Uri.EscapeDataString(item.Item2)}"));
    }

    private static bool IsValidVpa(string vpa)
    {
        var separator = vpa.IndexOf('@');
        return vpa.Length <= 255 && separator > 0 && separator < vpa.Length - 1 &&
            separator == vpa.LastIndexOf('@') &&
            vpa.All(character =>
                char.IsAsciiLetterOrDigit(character) || character is '.' or '_' or '-' or '@');
    }

    private static string FormatAmount(decimal amount) =>
        amount.ToString("0.00", CultureInfo.InvariantCulture);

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

    private DateOnly IndiaToday() =>
        DateOnly.FromDateTime(timeProvider.GetUtcNow().ToOffset(TimeSpan.FromHours(5.5)).DateTime);

    private static void Supersede(InvoicePaymentRequest? request, DateTimeOffset now)
    {
        if (request is null)
            return;
        request.IsCurrent = false;
        request.SupersededAt = now;
    }

    private async Task LockAsync(string key, CancellationToken cancellationToken) =>
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellationToken);
}
