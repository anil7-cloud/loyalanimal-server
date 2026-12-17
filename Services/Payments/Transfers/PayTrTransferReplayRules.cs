namespace LoyalAnimal.Server.Services.Payments.Transfers;

public static class PayTrTransferReplayRules
{
    public static bool Matches(
        PayTrTransferIdentity? existing,
        PayTrTransferIdentity? requested)
    {
        return PayTrTransferIdentityRules.IsValid(existing)
            && PayTrTransferIdentityRules.IsValid(requested)
            && existing!.ShopId == requested!.ShopId
            && existing.PaymentId == requested.PaymentId
            && existing.AmountMinor == requested.AmountMinor
            && string.Equals(
                existing.OperationKey,
                requested.OperationKey,
                StringComparison.Ordinal);
    }
}
