using Microsoft.EntityFrameworkCore;
using LoyalAnimal.Server.Data;
using LoyalAnimal.Server.Models;

namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public sealed class StoreSubscriptionInvalidation(
    AppDbContext db)
{
    internal async Task<int> InvalidateAsync(
        string store,
        string transactionId,
        bool sandbox,
        bool refunded,
        CancellationToken ct = default)
    {
        if (!StoreSubscriptionRules.IsSupportedStore(store))
            return 0;

        if (!StoreSubscriptionRules.IsValidTransaction(
            transactionId))
            return 0;

        var now = DateTime.UtcNow;

        return await db.Set<StoreSubscription>()
            .Where(x =>
                x.Store == store &&
                x.Sandbox == sandbox &&
                x.TransactionId == transactionId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(
                    x => x.Revoked,
                    true)
                .SetProperty(
                    x => x.Refunded,
                    x => x.Refunded || refunded)
                .SetProperty(
                    x => x.VerifiedAtUtc,
                    now),
                ct);
    }

    internal async Task<int> ExpireAsync(
        StoreSubscription subscription,
        DateTimeOffset providerExpiry,
        CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var expiry = providerExpiry.UtcDateTime;

        if (subscription.Store != "Google" ||
            subscription.UserId <= 0 ||
            !subscription.ProviderVerified ||
            subscription.Sandbox ||
            subscription.Revoked ||
            subscription.Refunded ||
            expiry > now ||
            expiry <= subscription.PurchasedAtUtc)
            return 0;

        return await db.Set<StoreSubscription>()
            .Where(x =>
                x.Id == subscription.Id &&
                x.UserId == subscription.UserId &&
                x.Store == subscription.Store &&
                x.TransactionId == subscription.TransactionId &&
                x.PurchaseTokenHash == subscription.PurchaseTokenHash &&
                x.VerifiedAtUtc == subscription.VerifiedAtUtc &&
                x.ExpiresAtUtc == subscription.ExpiresAtUtc &&
                x.ProviderVerified &&
                !x.Revoked &&
                !x.Refunded &&
                !x.Sandbox)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.ExpiresAtUtc, expiry)
                .SetProperty(x => x.VerifiedAtUtc, now),
                ct);
    }

}
