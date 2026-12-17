using System.Globalization;
using System.Security.Cryptography;

namespace LoyalAnimal.Server.Services.Payments;

public static class PayTrPaymentRules
{
    public static string CreateMerchantOid(bool testMode)
    {
        var prefix = testMode ? "LAT" : "LAP";

        return prefix +
            Convert.ToHexString(
                RandomNumberGenerator.GetBytes(24));
    }

    public static long ToMinorUnits(decimal amount)
    {
        if (amount <= 0)
            throw new ArgumentOutOfRangeException(
                nameof(amount));

        var minor = checked(amount * 100m);

        if (minor != decimal.Truncate(minor))
            throw new ArgumentException(
                "Invalid monetary precision.",
                nameof(amount));

        return checked((long)minor);
    }

    public static decimal FromMinorUnits(long amount)
    {
        if (amount < 0)
            throw new ArgumentOutOfRangeException(
                nameof(amount));

        return amount / 100m;
    }

    public static string FormatMinorUnits(long amount)
    {
        if (amount <= 0)
            throw new ArgumentOutOfRangeException(
                nameof(amount));

        return amount.ToString(
            CultureInfo.InvariantCulture);
    }

    public static bool MatchesEnvironment(
        string? merchantOid,
        bool testMode)
    {
        if (merchantOid is null ||
            merchantOid.Length != 51)
            return false;

        var prefix = testMode ? "LAT" : "LAP";

        if (!merchantOid.StartsWith(
                prefix,
                StringComparison.Ordinal))
            return false;

        foreach (var c in merchantOid.AsSpan(3))
        {
            if (!(c >= '0' && c <= '9') &&
                !(c >= 'A' && c <= 'F'))
                return false;
        }

        return true;
    }
}
