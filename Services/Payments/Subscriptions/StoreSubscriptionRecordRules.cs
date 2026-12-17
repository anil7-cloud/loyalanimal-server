namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public static class StoreSubscriptionRecordRules
{
    public static bool CanPersist(
        int userId,
        StoreVerificationRequest request,
        VerifiedStorePurchase purchase,
        DateTimeOffset now)
    {
        if (!StoreVerificationGuard.IsValid(userId, request))
            return false;

        if (purchase.Sandbox)
            return false;

        return StoreVerificationGuard.Matches(
            request,
            purchase,
            now,
            false);
    }
}
