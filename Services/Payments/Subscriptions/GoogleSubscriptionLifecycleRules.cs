using System.Text.Json;

namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public static class GoogleSubscriptionLifecycleRules
{
    public static bool IsActive(string? state)
        => state == "SUBSCRIPTION_STATE_ACTIVE";

    public static bool IsCanceled(string? state)
        => state == "SUBSCRIPTION_STATE_CANCELED";

    public static bool IsExpired(string? state)
        => state == "SUBSCRIPTION_STATE_EXPIRED";

    public static bool IsPending(string? state)
        => state == "SUBSCRIPTION_STATE_PENDING";

    public static bool IsPaused(string? state)
        => state == "SUBSCRIPTION_STATE_PAUSED";

    public static bool IsOnHold(string? state)
        => state == "SUBSCRIPTION_STATE_ON_HOLD";

    public static bool IsGracePeriod(string? state)
        => state == "SUBSCRIPTION_STATE_IN_GRACE_PERIOD";

    public static bool IsAcknowledged(string? state)
        => state == "ACKNOWLEDGEMENT_STATE_ACKNOWLEDGED";

    public static bool HasPaidAccess(
        string? state,
        DateTimeOffset expiry,
        DateTimeOffset now,
        bool sandbox)
    {
        if (sandbox || expiry <= now)
            return false;

        return IsActive(state) || IsCanceled(state);
    }

    public static bool IsKnownState(string? state)
    {
        return state is
            "SUBSCRIPTION_STATE_ACTIVE" or
            "SUBSCRIPTION_STATE_CANCELED" or
            "SUBSCRIPTION_STATE_EXPIRED" or
            "SUBSCRIPTION_STATE_PENDING" or
            "SUBSCRIPTION_STATE_PAUSED" or
            "SUBSCRIPTION_STATE_ON_HOLD" or
            "SUBSCRIPTION_STATE_IN_GRACE_PERIOD" or
            "SUBSCRIPTION_STATE_PENDING_PURCHASE_CANCELED";
    }

    public static bool HasLinkedPurchase(JsonElement root)
    {
        return root.ValueKind == JsonValueKind.Object
            && root.TryGetProperty(
                "linkedPurchaseToken", out _);
    }

    public static bool HasValidProduct(
        string? productId)
    {
        return StoreSubscriptionRules
            .ResolvePlan(productId) is not null;
    }
}
