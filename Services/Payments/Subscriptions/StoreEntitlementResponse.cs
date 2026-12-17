namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public sealed record StoreEntitlementResponse(
    string Plan,
    bool IsPremium,
    DateTimeOffset CheckedAtUtc)
{
    public static StoreEntitlementResponse Create(
        string? plan)
    {
        var normalized = plan switch
        {
            "Standard" => "Standard",
            "Medium" => "Medium",
            "Premium" => "Premium",
            _ => "Free"
        };

        return new StoreEntitlementResponse(
            normalized,
            StoreSubscriptionRules.PlanRank(normalized) > 0,
            DateTimeOffset.UtcNow);
    }
}
