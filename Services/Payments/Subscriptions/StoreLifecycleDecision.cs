namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public static class StoreLifecycleDecision
{
    public static bool CanInvalidate(
        StoreLifecycleResult result,
        bool providerVerified,
        bool ownerVerified)
    {
        if (!providerVerified || !ownerVerified)
            return false;

        return result is
            StoreLifecycleResult.Revoked or
            StoreLifecycleResult.Refunded;
    }

    public static bool CanRefresh(
        StoreLifecycleResult result,
        bool providerVerified,
        bool ownerVerified)
    {
        return providerVerified &&
            ownerVerified &&
            result == StoreLifecycleResult.Active;
    }

    public static bool ShouldRetry(
        StoreLifecycleResult result)
    {
        return result is
            StoreLifecycleResult.Unknown or
            StoreLifecycleResult.TemporaryFailure or
            StoreLifecycleResult.RequiresVerification;
    }
}
