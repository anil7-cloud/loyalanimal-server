using LoyalAnimal.Server.Models;

namespace LoyalAnimal.Server.Services.Payments.Transfers;

public static class PayTrTransferRecordReplayRules
{
    public static bool Matches(
        PayTrSellerTransferRecord? existing,
        PayTrTransferIdentity? requested,
        bool testMode)
    {
        if (!PayTrTransferRecordRules.IsValid(existing) ||
            !PayTrTransferIdentityRules.IsValid(requested))
            return false;

        if (existing!.IsTestMode != testMode)
            return false;

        var stored = new PayTrTransferIdentity(
            existing.ShopId,
            existing.PaymentId,
            existing.AmountMinor,
            existing.OperationKey);

        return PayTrTransferReplayRules.Matches(stored, requested);
    }
}
