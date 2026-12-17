namespace LoyalAnimal.Server.Services.Payments.Finance;

public static class PayTrFinancialOperationKey
{
    public static bool IsValid(string? value)
    {
        return value != null
            && value.Length == 36
            && Guid.TryParseExact(value, "D", out var key)
            && key != Guid.Empty
            && key.ToString("D") == value;
    }

    public static string Create()
        => Guid.NewGuid().ToString("D");
}
