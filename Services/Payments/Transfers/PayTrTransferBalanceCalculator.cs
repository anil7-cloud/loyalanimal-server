using LoyalAnimal.Server.Models;

namespace LoyalAnimal.Server.Services.Payments.Transfers;

public static class PayTrTransferBalanceCalculator
{
    public static PayTrTransferBalanceSnapshot? Calculate(
        long earnedMinor,
        int shopId,
        long paymentId,
        bool testMode,
        IEnumerable<PayTrSellerTransferRecord> records)
    {
        if (earnedMinor < 0 ||
            shopId <= 0 ||
            paymentId <= 0 ||
            records == null)
            return null;

        long reserved = 0;
        long transferred = 0;

        var references = new HashSet<string>(
            StringComparer.Ordinal);

        try
        {
            foreach (var record in records)
            {
                if (!PayTrTransferRecordRules.IsValid(record) ||
                    record.ShopId != shopId ||
                    record.PaymentId != paymentId ||
                    record.IsTestMode != testMode ||
                    !references.Add(record.ReferenceNo))
                    return null;

                if (PayTrTransferTransitionRules.HoldsReservation(
                        record.Status))
                {
                    reserved = checked(
                        reserved + record.AmountMinor);
                }
                else if (record.Status == PayTrTransferStatus.Succeeded)
                {
                    transferred = checked(
                        transferred + record.AmountMinor);
                }
            }

            var result = new PayTrTransferBalanceSnapshot(
                earnedMinor, reserved, transferred);

            return result.IsValid ? result : null;
        }
        catch (OverflowException)
        {
            return null;
        }
    }
}
