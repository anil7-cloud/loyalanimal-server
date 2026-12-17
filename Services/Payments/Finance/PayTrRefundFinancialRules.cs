namespace LoyalAnimal.Server.Services.Payments.Finance;

public static class PayTrRefundFinancialRules
{
    public static bool TryRemaining(
        long original,
        long refunded,
        long requested,
        out long remaining)
    {
        remaining = 0;

        if (original <= 0 || refunded < 0 || requested <= 0)
            return false;

        if (refunded > original)
            return false;

        if (requested > original - refunded)
            return false;

        remaining = original - refunded - requested;

        return true;
    }
}
