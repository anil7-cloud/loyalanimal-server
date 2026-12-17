using LoyalAnimal.Server.Models;

namespace LoyalAnimal.Server.Services.Payments.Transfers;

internal static class PayTrTransferRecordFactory
{
    internal static PayTrSellerTransferRecord? Create(
        PayTrTransferIdentity identity,
        PayTrTransferBalanceSnapshot balance,
        bool testMode,
        DateTime now)
    {
        if (!PayTrTransferIdentityRules.IsValid(identity) ||
            balance == null ||
            !balance.CanReserve(identity.AmountMinor) ||
            now == default ||
            now.Kind != DateTimeKind.Utc)
            return null;

        var record = new PayTrSellerTransferRecord
        {
            ShopId = identity.ShopId,
            PaymentId = identity.PaymentId,
            AmountMinor = identity.AmountMinor,
            OperationKey = identity.OperationKey,
            ReferenceNo = PayTrStableTransferReference.Create(identity),
            Currency = "TRY",
            Status = PayTrTransferStatus.Reserved,
            IsTestMode = testMode,
            CreatedAtUtc = now
        };

        return PayTrTransferRecordRules.IsValid(record)
            ? record
            : null;
    }
}
