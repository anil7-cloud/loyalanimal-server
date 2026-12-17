namespace LoyalAnimal.Server.Services.Payments.Transfers;

public static class PayTrTransferIdentityRules
{
    public static bool IsValid(PayTrTransferIdentity? identity)
    {
        return identity != null
            && identity.ShopId > 0
            && identity.PaymentId > 0
            && identity.AmountMinor > 0
            && Guid.TryParseExact(
                identity.OperationKey, "D", out var key)
            && key != Guid.Empty
            && key.ToString("D") == identity.OperationKey;
    }
}
