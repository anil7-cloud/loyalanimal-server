using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace LoyalAnimal.Server.Services.Payments.Idempotency;

public static class PayTrStableRefundReference
{
    public static string Create(int userId, string key)
    {
        if (userId <= 0 ||
            !Guid.TryParseExact(key, "D", out var parsed) ||
            parsed == Guid.Empty ||
            parsed.ToString("D") != key)
            throw new ArgumentException("Invalid refund identity");

        var input = "loyal-refund-v1:" +
            userId.ToString(CultureInfo.InvariantCulture) +
            ":" + key;

        var hash = SHA256.HashData(
            Encoding.UTF8.GetBytes(input));

        return "LAR" + Convert.ToHexString(hash.AsSpan(0, 16));
    }
}
