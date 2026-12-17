using System.Security.Cryptography;
using System.Text;
using System.Globalization;

namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public sealed class StoreAccountBinding
{
    private static byte[] GetKey()
    {
        var value = Environment.GetEnvironmentVariable(
            "STORE_ACCOUNT_BINDING_KEY");

        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException(
                "Store account binding is not configured.");

        var key = Convert.FromBase64String(value);

        if (key.Length < 32)
            throw new InvalidOperationException(
                "Store account binding key is too short.");

        return key;
    }

    private static byte[] Derive(int userId, string store)
    {
        if (userId <= 0)
            throw new ArgumentOutOfRangeException(nameof(userId));

        var input = Encoding.UTF8.GetBytes(
            $"loyalanimal:v1:{store}:" +
            userId.ToString(CultureInfo.InvariantCulture));

        var key = GetKey();

        try
        {
            return HMACSHA256.HashData(key, input);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    public Guid AppleAccountToken(int userId)
    {
        var hash = Derive(userId, "Apple");

        var bytes = hash[..16];

        bytes[7] = (byte)((bytes[7] & 0x0F) | 0x40);
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80);

        return new Guid(bytes);
    }

    public string GoogleAccountId(int userId)
    {
        return Convert.ToHexString(
            Derive(userId, "Google"))
            .ToLowerInvariant();
    }

    public bool MatchesApple(int userId, string? token)
    {
        return Guid.TryParse(token, out var parsed)
            && parsed == AppleAccountToken(userId);
    }

    public bool MatchesGoogle(int userId, string? token)
    {
        return StorePurchaseSecurity.FixedEquals(
            GoogleAccountId(userId), token);
    }
}
