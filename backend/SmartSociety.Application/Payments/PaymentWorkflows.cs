using System.Globalization;
using SmartSociety.Domain.Billing;
using SmartSociety.Domain.Societies;

namespace SmartSociety.Application.Payments;

public readonly record struct PaymentLineAllocation(
    decimal Line, decimal Tax, decimal Total);

public sealed class PaymentWorkflows
{
    public CreatePayment ValidatePayment(CreatePayment request)
    {
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }
        if (request.FlatId == Guid.Empty ||
            request.Amount <= 0 ||
            decimal.Round(request.Amount, 2) != request.Amount)
        {
            throw new PaymentValidationException(
                "Amount must be a positive value with two decimal places.");
        }
        if (string.IsNullOrWhiteSpace(request.Mode) ||
            request.Mode.Trim().Length > 50)
        {
            throw new PaymentValidationException(
                "Payment mode is invalid.");
        }
        if (string.IsNullOrWhiteSpace(request.PayerReference) ||
            request.PayerReference.Trim().Length > 200)
        {
            throw new PaymentValidationException(
                "Payer reference is invalid.");
        }
        if (request.ExternalReference is not null &&
            (string.IsNullOrWhiteSpace(request.ExternalReference) ||
             request.ExternalReference.Trim().Length > 200))
        {
            throw new PaymentValidationException(
                "External reference is invalid.");
        }

        return request with
        {
            Mode = request.Mode.Trim(),
            PayerReference = request.PayerReference.Trim(),
            ExternalReference = request.ExternalReference?.Trim()
        };
    }

    public void ValidateUpiReconciliation(
        CreateUpiPaymentReconciliation request)
    {
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }
        if (string.IsNullOrWhiteSpace(request.RequestReference) ||
            request.RequestReference.Trim().Length > 35)
        {
            throw new PaymentValidationException(
                "The UPI payment reference is invalid.");
        }
        if (string.IsNullOrWhiteSpace(request.BankTransactionId) ||
            request.BankTransactionId.Trim().Length > 200)
        {
            throw new PaymentValidationException(
                "The bank transaction ID is invalid.");
        }
    }

    public CreatePayment ParseReplacement(
        PaymentCorrection replacement, Guid originalFlatId)
    {
        if (replacement.FlatId != originalFlatId)
        {
            throw new PaymentValidationException(
                "A replacement payment must use the original flat.");
        }
        return ValidatePayment(new CreatePayment(
            replacement.FlatId,
            ParseMoney(replacement.Amount),
            ParseDate(replacement.PaymentDate),
            replacement.Mode,
            replacement.PayerReference,
            replacement.ExternalReference));
    }

    public void ValidateAdjustment(CreateFinancialAdjustment request)
    {
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }
        if (string.IsNullOrWhiteSpace(request.Reason) ||
            request.Reason.Trim().Length > 1000)
        {
            throw new PaymentValidationException(
                "A reason of at most 1000 characters is required.");
        }
    }

    public bool IsPrivileged(IReadOnlyList<string> roles) =>
        roles.Contains(SocietyRoleNames.SocietyAdministrator) ||
        roles.Contains(SocietyRoleNames.Treasurer);

    public PaymentLineAllocation SplitAllocation(
        decimal remaining,
        decimal lineOutstanding,
        decimal taxOutstanding)
    {
        var outstanding = lineOutstanding + taxOutstanding;
        if (remaining <= 0 || outstanding <= 0)
        {
            return new PaymentLineAllocation(0, 0, 0);
        }

        var amount = Math.Min(remaining, outstanding);
        decimal taxAmount;
        decimal lineAmount;
        if (amount == outstanding)
        {
            lineAmount = lineOutstanding;
            taxAmount = taxOutstanding;
        }
        else
        {
            taxAmount = RoundMoney(amount * taxOutstanding / outstanding);
            taxAmount = Math.Min(taxAmount, taxOutstanding);
            lineAmount = amount - taxAmount;
            if (lineAmount > lineOutstanding)
            {
                lineAmount = lineOutstanding;
                taxAmount = amount - lineAmount;
            }
        }
        return new PaymentLineAllocation(lineAmount, taxAmount, amount);
    }

    public InvoiceStatus DetermineInvoiceStatus(decimal outstanding, decimal total) =>
        outstanding <= 0
            ? InvoiceStatus.Paid
            : outstanding < total
                ? InvoiceStatus.PartiallyPaid
                : InvoiceStatus.Issued;

    public decimal RoundMoney(decimal amount) =>
        decimal.Round(amount, 2, MidpointRounding.AwayFromZero);

    public string Money(decimal amount) =>
        amount.ToString("0.00", CultureInfo.InvariantCulture);

    public int CheckedOffset(int page, int pageSize)
    {
        ValidatePage(page, pageSize);
        var offset = ((long)page - 1) * pageSize;
        if (offset > int.MaxValue)
        {
            throw new PaymentValidationException(
                "The requested page is too large.");
        }
        return (int)offset;
    }

    public void ValidatePage(int page, int pageSize)
    {
        if (page < 1 ||
            pageSize is < 1 or > 100 ||
            ((long)page - 1) * pageSize > int.MaxValue)
        {
            throw new PaymentValidationException("Invalid pagination.");
        }
    }

    private static decimal ParseMoney(string value)
    {
        if (!decimal.TryParse(
                value,
                NumberStyles.Number,
                CultureInfo.InvariantCulture,
                out var parsed))
        {
            throw new PaymentValidationException(
                "Amount must be a decimal string.");
        }
        return parsed;
    }

    private static CivilDate ParseDate(string value)
    {
        if (!CivilDate.TryParseExact(
                value,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var parsed))
        {
            throw new PaymentValidationException(
                "Payment date must use YYYY-MM-DD.");
        }
        return parsed;
    }
}
