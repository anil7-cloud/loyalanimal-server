using LoyalAnimal.Server.Models;

namespace LoyalAnimal.Server.Services.Payments.Idempotency;

public static class PayTrRefundReplayRules
{
    public static bool Matches(
        PaymentRefund? refund,
        int userId,
        long paymentId,
        long amountMinor,
        string? reason,
        string reference)
    {
        return refund != null
            && refund.Id > 0
            && userId > 0
            && paymentId > 0
            && amountMinor > 0
            && !string.IsNullOrWhiteSpace(reason)
            && !refund.IsTestMode
            && refund.Currency == "TRY"
            && refund.RequestedByUserId == userId
            && refund.PaymentId == paymentId
            && refund.AmountMinor == amountMinor
            && string.Equals(refund.Reason, reason.Trim(),
                StringComparison.Ordinal)
            && string.Equals(refund.ReferenceNo, reference,
                StringComparison.Ordinal);
    }
}
