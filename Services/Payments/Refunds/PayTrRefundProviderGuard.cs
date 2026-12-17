using LoyalAnimal.Server.Models;

namespace LoyalAnimal.Server.Services.Payments.Refunds;

public static class PayTrRefundProviderGuard
{
    public static bool MatchesReportedSuccess(
        PaymentTransaction? payment,
        PaymentRefund? refund,
        PayTrRefundProviderResult? result)
    {
        if (payment == null
            || refund == null
            || result == null)
            return false;

        if (result.Outcome !=
            PayTrRefundProviderOutcome.ReportedSuccess)
            return false;

        if (string.IsNullOrWhiteSpace(payment.MerchantOid)
            || string.IsNullOrWhiteSpace(refund.ReferenceNo))
            return false;

        if (!string.Equals(
            payment.MerchantOid,
            result.MerchantOid,
            StringComparison.Ordinal))
            return false;

        if (!string.Equals(
            refund.ReferenceNo,
            result.ReferenceNo,
            StringComparison.Ordinal))
            return false;

        if (result.AmountMinor != refund.AmountMinor)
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
            || refund.AmountMinor <= 0
            || refund.AmountMinor > payment.AmountMinor
            || refund.Status is not
                ("Processing" or "Unknown"))
            return false;

        return true;
    }
}
