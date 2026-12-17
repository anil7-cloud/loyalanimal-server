using System.Security.Cryptography;
using System.Text;

namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public static class StorePurchaseSecurity
{
    public static string HashReference(string reference)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reference);

        if (reference.Length > 4096 ||
            reference.Any(char.IsControl))
        {
            throw new ArgumentException(
                "Invalid purchase reference.");
        }

        return Convert.ToHexString(
            SHA256.HashData(
                Encoding.UTF8.GetBytes(reference)))
            .ToLowerInvariant();
    }

    public static bool FixedEquals(string? first, string? second)
    {
        if (string.IsNullOrEmpty(first) ||
            string.IsNullOrEmpty(second))
            return false;

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(first),
            Encoding.UTF8.GetBytes(second));
    }

    public static bool IsValidReference(string? value)
    {
        return !string.IsNullOrWhiteSpace(value)
            && value.Length <= 4096
            && value == value.Trim()
            && !value.Any(char.IsControl);
    }
}
