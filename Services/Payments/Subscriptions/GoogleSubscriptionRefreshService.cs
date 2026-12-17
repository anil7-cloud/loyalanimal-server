using LoyalAnimal.Server.Models;

namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public sealed class GoogleSubscriptionRefreshService(
    StoreReferenceRepository references,
    StorePurchaseCoordinator coordinator,
    StoreLifecycleOptions options,
    GoogleStoreTransactionClient client,
    StoreAccountBinding binding,
    GooglePurchaseCompletionService completion,
    StoreSubscriptionInvalidation invalidation)
{
    public async Task<StoreLifecycleResult> RefreshAsync(
        StoreSubscription subscription,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        if (!options.Enabled ||
            subscription.Store != "Google" ||
            subscription.UserId <= 0 ||
            !subscription.ProviderVerified ||
            subscription.Revoked ||
            subscription.Refunded ||
            subscription.Sandbox)
            return StoreLifecycleResult.Unknown;

        var reference = await references.ReadAsync(
            subscription.UserId,
            subscription.Store,
            subscription.TransactionId,
            ct);

        if (reference is null)
            return StoreLifecycleResult.RequiresVerification;

        using var document =
            await client.GetSubscriptionAsync(reference, ct);

        if (document is null)
            return StoreLifecycleResult.TemporaryFailure;

        var root = document.RootElement;

        if (GoogleSubscriptionResponse.IsSandbox(root) ||
            !binding.MatchesGoogle(
                subscription.UserId,
                GoogleSubscriptionResponse.ReadAccountId(root)))
            return StoreLifecycleResult.RequiresVerification;

        var state = GoogleSubscriptionResponse.ReadString(
            root, "subscriptionState");

        var expiry = GoogleSubscriptionResponse.ReadExpiry(
            root, subscription.ProductId);

        if (expiry is null ||
            !GoogleSubscriptionLifecycleRules.IsKnownState(state))
            return StoreLifecycleResult.RequiresVerification;

        if (GoogleSubscriptionLifecycleRules.IsExpired(state) &&
            expiry.Value <= DateTimeOffset.UtcNow)
        {
            var affected = await invalidation.ExpireAsync(
                subscription, expiry.Value, ct);

            return affected == 1
                ? StoreLifecycleResult.Expired
                : StoreLifecycleResult.RequiresVerification;
        }

        if (!GoogleSubscriptionLifecycleRules.HasPaidAccess(
            state, expiry.Value, DateTimeOffset.UtcNow, false))
            return StoreLifecycleResult.RequiresVerification;

        var request = new StoreVerificationRequest(
            "Google",
            subscription.ProductId,
            reference);

        var refreshed = await coordinator.CompleteAsync(
            subscription.UserId,
            request,
            ct);

        if (!refreshed)
            return StoreLifecycleResult.RequiresVerification;

        var confirmed = await completion.CompleteAsync(
            subscription.UserId,
            request,
            ct);

        return confirmed
            ? StoreLifecycleResult.Active
            : StoreLifecycleResult.RequiresVerification;
    }
}
