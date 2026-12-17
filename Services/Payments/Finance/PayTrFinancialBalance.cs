namespace LoyalAnimal.Server.Services.Payments.Finance;

public static class PayTrFinancialBalance
{
    public static bool TryCalculate(
        long gross,
        long commission,
        long withholding,
        out long net)
    {
        net = 0;

        if (gross < 0 || commission < 0 || withholding < 0)
            return false;

        if (commission > gross)
            return false;

        if (withholding > gross - commission)
            return false;

        net = gross - commission - withholding;

        return true;
    }
}
