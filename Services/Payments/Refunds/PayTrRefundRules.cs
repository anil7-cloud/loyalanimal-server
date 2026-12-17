using System.Globalization;
using LoyalAnimal.Server.Models;

namespace LoyalAnimal.Server.Services.Payments.Refunds;

public static class PayTrRefundRules
{
    public static bool CanReserve(
        PaymentTransaction? payment,
        long requestedMinor,
        long refundedMinor,
        long reservedMinor)
    {
        if (payment == null
            || payment.Id <= 0
            || payment.BuyerUserId <= 0
            || payment.ReferenceId <= 0
            || payment.Provider != "PayTR"
            || payment.Currency != "TRY"
            || payment.IsTestMode
            || payment.PaidAtUtc == null
            || payment.RefundedAtUtc != null
            || payment.Status is not
                ("Paid" or "PartiallyRefunded")
            || payment.AmountMinor <= 0
            || payment.ReceivedAmountMinor
                != payment.AmountMinor
            || requestedMinor <= 0
            || refundedMinor < 0
            || reservedMinor < 0)
            return false;

        if (refundedMinor > payment.AmountMinor)
            return false;

        long remaining =
            payment.AmountMinor - refundedMinor;

        if (reservedMinor > remaining)
            return false;

        remaining -= reservedMinor;

        return requestedMinor <= remaining;
    }

    public static string FormatAmount(long amountMinor)
    {
        if (amountMinor <= 0)
            throw new ArgumentOutOfRangeException(
                nameof(amountMinor));

        return (amountMinor / 100m).ToString(
            "F2",
            CultureInfo.InvariantCulture);
    }

    public static string CreateReference()
        => "LAR" + Guid.NewGuid().ToString("N")
            .ToUpperInvariant();
}
