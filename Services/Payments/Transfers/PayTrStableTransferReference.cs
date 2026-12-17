using System.Security.Cryptography;
using System.Text;

namespace LoyalAnimal.Server.Services.Payments.Transfers;

public static class PayTrStableTransferReference
{
    public static string Create(PayTrTransferIdentity identity)
    {
        if (!PayTrTransferIdentityRules.IsValid(identity))
            throw new ArgumentException("Invalid transfer identity");

        var value = FormattableString.Invariant(
            $"loyal-transfer-v1:{identity.ShopId}:{identity.OperationKey}");

        var hash = SHA256.HashData(
            Encoding.UTF8.GetBytes(value));

        return "LAT" + Convert.ToHexString(hash.AsSpan(0, 16));
    }
}
