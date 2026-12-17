namespace LoyalAnimal.Server.Services.Payments.Finance;

public static class PayTrTransferFinancialRules
{
    public static bool CanTransfer(
        long earned,
        long reserved,
        long transferred,
        long requested)
    {
        if (earned <= 0 || reserved < 0 ||
            transferred < 0 || requested <= 0)
            return false;

        if (reserved > earned)
            return false;

        var available = earned - reserved;

        if (transferred > available)
            return false;

        return requested <= available - transferred;
    }
}
