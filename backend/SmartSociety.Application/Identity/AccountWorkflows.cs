using System.Security.Cryptography;
using System.Text;

namespace SmartSociety.Application.Identity;

public sealed class AccountWorkflows
{
    public string NormalizeUsername(string username)
    {
        if (string.IsNullOrWhiteSpace(username))
            throw new AccountValidationException("A username is required.");
        var value = username.Trim();
        if (value.Length is < 2 or > 128)
            throw new AccountValidationException(
                "The username must contain between 2 and 128 characters.");
        foreach (var character in value)
        {
            if (!(char.IsLetterOrDigit(character) || character is '_' or '.' or '-'))
                throw new AccountValidationException(
                    "Usernames may contain letters, digits, underscores, periods, and hyphens.");
        }
        return value;
    }

    public string NormalizePrefix(string prefix)
    {
        var value = NormalizeUsername(prefix).ToLowerInvariant();
        if (value.Length > 32 || value.IndexOf('.') >= 0 || value.IndexOf('-') >= 0)
            throw new AccountValidationException(
                "A society, building, or wing prefix must contain 2 to 32 letters, digits, or underscores.");
        return value;
    }

    public string AdministratorUsername(string societyPrefix) =>
        $"{NormalizePrefix(societyPrefix)}_admin";

    public string SocietyRoleUsername(string societyPrefix, string role)
    {
        var suffix = role switch
        {
            "SocietyAdministrator" => "secretary",
            "Treasurer" => "treasurer",
            _ => throw new AccountValidationException(
                "This society role does not have a reserved username convention.")
        };
        return $"{NormalizePrefix(societyPrefix)}_{suffix}";
    }

    public string ResidentUsername(
        string societyPrefix, string buildingPrefix, string wingPrefix, string flatNumber)
    {
        var flat = NormalizeUsername(flatNumber).Replace('.', '_').Replace('-', '_')
            .ToLowerInvariant();
        return $"{NormalizePrefix(societyPrefix)}_{NormalizePrefix(buildingPrefix)}_" +
               $"{NormalizePrefix(wingPrefix)}_{flat}";
    }

    public string GenerateTemporaryPassword()
    {
        const string upper = "ABCDEFGHJKLMNPQRSTUVWXYZ";
        const string lower = "abcdefghijkmnopqrstuvwxyz";
        const string digits = "23456789";
        const string symbols = "!@#$%";
        var alphabet = upper + lower + digits + symbols;
        var bytes = new byte[15];
        using var random = RandomNumberGenerator.Create();
        random.GetBytes(bytes);
        var password = new StringBuilder(16);
        password.Append(upper[bytes[0] % upper.Length]);
        password.Append(lower[bytes[1] % lower.Length]);
        password.Append(digits[bytes[2] % digits.Length]);
        password.Append(symbols[bytes[3] % symbols.Length]);
        for (var index = 4; index < bytes.Length; index++)
            password.Append(alphabet[bytes[index] % alphabet.Length]);
        return password.ToString();
    }
}

public sealed class AccountValidationException(string message)
    : InvalidOperationException(message);
