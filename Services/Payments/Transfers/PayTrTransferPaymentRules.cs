using LoyalAnimal.Server.Models;

namespace LoyalAnimal.Server.Services.Payments.Transfers;

public static class PayTrTransferPaymentRules
{
    public static bool IsEligible(
        PaymentTransaction? payment,
        PayTrTransferIdentity? identity,
        bool testMode)
    {
        if (payment == null ||
            !PayTrTransferIdentityRules.IsValid(identity))
            return false;

        return payment.Id == identity!.PaymentId
            && payment.Provider == "PayTR"
            && payment.Currency == "TRY"
            && payment.IsTestMode == testMode
            && payment.AmountMinor > 0
            && payment.ReceivedAmountMinor == payment.AmountMinor
            && identity.AmountMinor <= payment.AmountMinor
            && payment.PaidAtUtc.HasValue
            && !payment.RefundedAtUtc.HasValue
            && payment.Status == "Paid";
    }
}
