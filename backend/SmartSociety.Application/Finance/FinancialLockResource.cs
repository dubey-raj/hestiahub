using System.Security.Cryptography;
using System.Text;

namespace SmartSociety.Application.Finance;

public static class FinancialLockResource
{
    public static string Flat(Guid flatId) => $"hestiahub:flat:{flatId:D}";

    public static string ChargeRules(Guid societyId) => $"hestiahub:charge-rules:{societyId:D}";

    public static string BillingCycles(Guid societyId) => $"hestiahub:billing-cycles:{societyId:D}";

    public static string PenaltyPolicy(Guid societyId) => $"hestiahub:penalty-policy:{societyId:D}";

    public static string PaymentRequest(Guid societyId, Guid invoiceId) =>
        $"hestiahub:upi-request:{societyId:D}:{invoiceId:D}";

    public static string ExternalReference(Guid societyId, string reference)
    {
        if (reference is null)
            throw new ArgumentNullException(nameof(reference));
        using var sha = SHA256.Create();
        var digest = sha.ComputeHash(Encoding.UTF8.GetBytes(reference));
        var hex = new StringBuilder(digest.Length * 2);
        foreach (var value in digest)
            hex.Append(value.ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
        return $"hestiahub:payment-reference:{societyId:D}:{hex}";
    }
}
