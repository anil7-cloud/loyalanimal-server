namespace LoyalAnimal.Server.Services.Payments.Refunds;

public static class PayTrRefundPaymentStatus
{
    public static string Calculate(
        long originalAmountMinor,
        long refundedAmountMinor)
    {
        if (originalAmountMinor <= 0
            || refundedAmountMinor < 0
            || refundedAmountMinor > originalAmountMinor)
            throw new ArgumentOutOfRangeException(
                nameof(refundedAmountMinor));

        if (refundedAmountMinor == 0)
            return "Paid";

        if (refundedAmountMinor == originalAmountMinor)
            return "Refunded";

        return "PartiallyRefunded";
    }
}
