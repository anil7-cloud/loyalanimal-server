namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public static class StoreSubscriptionRules
{
    public static string? ResolvePlan(string? productId)
        => productId switch
        {
            "standard_plan" => "Standard",
            "medium_plan" => "Medium",
            "premium_plan" => "Premium",
            _ => null
        };

    public static bool IsSupportedStore(string? store)
        => store is "Apple" or "Google";

    public static bool IsValidTransaction(string? transactionId)
        => !string.IsNullOrWhiteSpace(transactionId)
           && transactionId.Length <= 512
           && transactionId == transactionId.Trim()
           && !transactionId.Any(char.IsControl);

    public static bool IsActive(
        DateTimeOffset purchasedAt,
        DateTimeOffset expiresAt,
        DateTimeOffset now,
        bool revoked,
        bool refunded,
        bool providerVerified,
        bool sandbox,
        bool allowSandbox)
    {
        if (!providerVerified || revoked || refunded)
            return false;

        if (sandbox && !allowSandbox)
            return false;

        return purchasedAt <= now
            && expiresAt > purchasedAt
            && expiresAt > now;
    }

    public static int PlanRank(string? plan)
        => plan switch
        {
            "Standard" => 1,
            "Medium" => 2,
            "Premium" => 3,
            _ => 0
        };
}
