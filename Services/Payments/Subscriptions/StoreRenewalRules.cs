using LoyalAnimal.Server.Models;

namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public static class StoreRenewalRules
{
    public static bool CanUpdate(
        StoreSubscription existing,
        VerifiedStorePurchase incoming,
        int userId,
        DateTimeOffset now)
    {
        if (userId <= 0 ||
            existing.UserId != userId)
            return false;

        if (existing.Revoked ||
            existing.Refunded ||
            !existing.ProviderVerified)
            return false;

        if (incoming.Revoked ||
            incoming.Refunded ||
            incoming.Sandbox ||
            existing.Sandbox)
            return false;

        if (existing.Store != incoming.Store ||
            existing.ProductId != incoming.ProductId ||
            existing.TransactionId != incoming.TransactionId ||
            existing.OriginalTransactionId !=
                incoming.OriginalTransactionId)
            return false;

        if (!StorePurchaseSecurity.FixedEquals(
            existing.PurchaseTokenHash,
            incoming.PurchaseTokenHash))
            return false;

        if (!StoreSubscriptionRules.IsSupportedStore(
            incoming.Store))
            return false;

        if (StoreSubscriptionRules.ResolvePlan(
            incoming.ProductId) is null)
            return false;

        if (incoming.PurchasedAt.UtcDateTime !=
            existing.PurchasedAtUtc)
            return false;

        if (!StoreSubscriptionRules.IsActive(
            incoming.PurchasedAt,
            incoming.ExpiresAt,
            now,
            incoming.Revoked,
            incoming.Refunded,
            true,
            incoming.Sandbox,
            false))
            return false;

        if (incoming.ExpiresAt.UtcDateTime ==
            existing.ExpiresAtUtc)
            return true;

        return incoming.Store == "Google" &&
            incoming.ExpiresAt.UtcDateTime >
                existing.ExpiresAtUtc;
    }
}
