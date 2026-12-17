namespace LoyalAnimal.Server.Services.Payments.Refunds;

public static class PayTrRefundIdempotencyRules
{
    public static bool IsValid(string? key)
    {
        return key != null
            && key.Length == 36
            && Guid.TryParseExact(key, "D", out var value)
            && value != Guid.Empty
            && key == value.ToString("D");
    }

    public static string CreateKey()
        => Guid.NewGuid().ToString("D");
}
