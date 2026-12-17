namespace LoyalAnimal.Server.Services.Payments.Finance;

public static class PayTrFinancialAmount
{
    public static bool TryToMinor(decimal amount, out long minor)
    {
        minor = 0;

        if (amount <= 0 || amount > long.MaxValue / 100m)
            return false;

        var value = amount * 100m;

        if (value != decimal.Truncate(value))
            return false;

        minor = (long)value;

        return true;
    }

    public static decimal ToMajor(long minor)
        => minor / 100m;
}
