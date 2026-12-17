using LoyalAnimal.Server.Models;

namespace LoyalAnimal.Server.Services.Payments.Transfers;

public static class PayTrTransferRecordRules
{
    public static bool IsValid(PayTrSellerTransferRecord? record)
    {
        if (record == null || record.Currency != "TRY")
            return false;

        var identity = new PayTrTransferIdentity(
            record.ShopId,
            record.PaymentId,
            record.AmountMinor,
            record.OperationKey);

        if (!PayTrTransferIdentityRules.IsValid(identity))
            return false;

        if (!PayTrTransferReferenceRules.IsValid(record.ReferenceNo))
            return false;

        if (record.ReferenceNo !=
            PayTrStableTransferReference.Create(identity))
            return false;

        return PayTrTransferTimestampRules.IsValid(
            record.Status,
            record.CreatedAtUtc,
            record.ApprovedAtUtc,
            record.StartedAtUtc,
            record.CompletedAtUtc);
    }
}
