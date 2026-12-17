using LoyalAnimal.Server.Models;

namespace LoyalAnimal.Server.Services.Payments.Refunds;

public static class PayTrRefundCompletionRules
{
    public static bool CanApply(
        PaymentTransaction? payment,
        PaymentRefund? refund,
        long confirmedAmountMinor,
        long previouslyRefundedMinor)
    {
        if (payment == null || refund == null)
            return false;

        if (payment.Id <= 0
            || refund.Id <= 0
            || payment.Id != refund.PaymentId
            || payment.BuyerUserId <= 0
            || payment.BuyerUserId != refund.RequestedByUserId
            || payment.Provider != "PayTR"
            || payment.Currency != "TRY"
            || refund.Currency != "TRY"
            || payment.IsTestMode
            || refund.IsTestMode
            || payment.PaidAtUtc == null
            || payment.RefundedAtUtc != null
            || refund.StartedAtUtc == null
            || refund.CompletedAtUtc != null
            || payment.Status is not
                ("Paid" or "PartiallyRefunded")
            || refund.Status is not
                ("Processing" or "Unknown")
            || payment.AmountMinor <= 0
            || payment.ReceivedAmountMinor != payment.AmountMinor
            || refund.AmountMinor <= 0
            || confirmedAmountMinor != refund.AmountMinor
            || previouslyRefundedMinor < 0
            || previouslyRefundedMinor > payment.AmountMinor)
            return false;

        return refund.AmountMinor <=
            payment.AmountMinor - previouslyRefundedMinor;
    }
}
