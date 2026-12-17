using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace LoyalAnimal.Server.Services.Payments;

public sealed class PayTrCallbackVerifier
{
    private readonly PayTrOptions _options;

    public PayTrCallbackVerifier(PayTrOptions options)
    {
        _options = options;
    }

    public bool Verify(
        string? merchantOid,
        string? status,
        string? totalAmount,
        string? receivedHash)
    {
        if (!_options.IsConfigured)
            return false;

        if (string.IsNullOrEmpty(merchantOid) ||
            merchantOid.Length > 64 ||
            !Regex.IsMatch(
                merchantOid,
                @"\A[A-Za-z0-9]+\z"))
            return false;

        if (status != "success" &&
            status != "failed")
            return false;

        if (string.IsNullOrEmpty(totalAmount) ||
            totalAmount.Length > 18 ||
            !Regex.IsMatch(totalAmount, @"\A[0-9]+\z"))
            return false;

        if (!long.TryParse(
                totalAmount,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var amount))
            return false;

        if (amount < 0 ||
            (status == "success" && amount == 0))
            return false;

        if (string.IsNullOrEmpty(receivedHash) ||
            receivedHash.Length != 44)
            return false;

        Span<byte> received = stackalloc byte[32];

        if (!Convert.TryFromBase64String(
                receivedHash,
                received,
                out var written) ||
            written != 32)
            return false;

        var message = string.Concat(
            merchantOid,
            _options.MerchantSalt,
            status,
            totalAmount);

        var key = Encoding.UTF8.GetBytes(
            _options.MerchantKey);

        var data = Encoding.UTF8.GetBytes(message);

        try
        {
            var expected = HMACSHA256.HashData(
                key, data);

            try
            {
                return CryptographicOperations
                    .FixedTimeEquals(expected, received);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(expected);
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            CryptographicOperations.ZeroMemory(data);
            CryptographicOperations.ZeroMemory(received);
        }
    }
}
