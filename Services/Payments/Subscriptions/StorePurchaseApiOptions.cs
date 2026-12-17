namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public sealed class StorePurchaseApiOptions
{
    public bool Enabled =>
        string.Equals(
            Environment.GetEnvironmentVariable(
                "STORE_PURCHASE_API_ENABLED"),
            "true",
            StringComparison.OrdinalIgnoreCase);
}
