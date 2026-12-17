using LoyalAnimal.Server.Models;

namespace LoyalAnimal.Server.Services.Payments;

public static class PayTrSettlementGuard
{
    public static bool CanSettle(
        PaymentTransaction payment,
        long verifiedAmountMinor,
        bool providerConfirmed,
        bool providerTestMode)
    {
        if (payment is null ||
            !providerConfirmed ||
            providerTestMode ||
            payment.IsTestMode)
            return false;

        if (payment.Id <= 0 ||
            payment.BuyerUserId <= 0 ||
            payment.ReferenceId <= 0)
            return false;

        if (payment.Provider != "PayTR" ||
            payment.Currency != "TRY" ||
            payment.Status !=
                PaymentTransactionStatus.ReviewRequired)
            return false;

        if (payment.Purpose != PaymentPurpose.PetShopOrder &&
            payment.Purpose != PaymentPurpose.PetSitterBooking)
            return false;

        if (payment.AmountMinor <= 0 ||
            verifiedAmountMinor <= 0 ||
            payment.AmountMinor != verifiedAmountMinor ||
            payment.ReceivedAmountMinor != verifiedAmountMinor)
            return false;

        if (payment.PaidAtUtc.HasValue ||
            payment.FailedAtUtc.HasValue ||
            payment.RefundedAtUtc.HasValue)
            return false;

        return PayTrPaymentRules.MatchesEnvironment(
            payment.MerchantOid, false);
    }
}
