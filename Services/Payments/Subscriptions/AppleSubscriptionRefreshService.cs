using LoyalAnimal.Server.Models;

namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public sealed class AppleSubscriptionRefreshService(
    AppleSubscriptionStatusClient client,
    AppleJwsVerifier jws,
    StoreProviderOptions providerOptions,
    StoreAccountBinding binding,
    StorePurchaseCoordinator coordinator,
    StoreLifecycleOptions lifecycleOptions,
    AppleRevocationVerifier revocation,
    StoreSubscriptionInvalidation invalidation)
{
    public async Task<StoreLifecycleResult> RefreshAsync(
        StoreSubscription subscription,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        if (!lifecycleOptions.Enabled ||
            !providerOptions.AppleConfigured ||
            subscription.Store != "Apple" ||
            subscription.UserId <= 0 ||
            !subscription.ProviderVerified ||
            subscription.Revoked ||
            subscription.Refunded ||
            subscription.Sandbox)
            return StoreLifecycleResult.Unknown;

        using var status = await client.GetStatusAsync(
            subscription.OriginalTransactionId, ct);

        if (status is null)
            return StoreLifecycleResult.TemporaryFailure;

        if (revocation.Verify(
            subscription, status.RootElement))
        {
            var affected = await invalidation.InvalidateAsync(
                subscription.Store,
                subscription.TransactionId,
                false,
                false,
                ct);

            return affected == 1
                ? StoreLifecycleResult.Revoked
                : StoreLifecycleResult.RequiresVerification;
        }

        var signed =
            AppleSubscriptionStatusRules.FindActiveTransaction(
                status.RootElement,
                subscription.OriginalTransactionId,
                providerOptions.AppleBundleId);

        if (signed is null)
            return StoreLifecycleResult.RequiresVerification;

        using var verified = jws.Verify(signed);

        if (verified is null)
            return StoreLifecycleResult.RequiresVerification;

        var root = verified.RootElement;

        string? Read(string name) =>
            AppleSubscriptionStatusRules.ReadString(root, name);

        if (Read("bundleId") != providerOptions.AppleBundleId ||
            Read("environment") != "Production" ||
            Read("originalTransactionId") !=
                subscription.OriginalTransactionId ||
            Read("type") != "Auto-Renewable Subscription")
            return StoreLifecycleResult.RequiresVerification;

        if (!binding.MatchesApple(
            subscription.UserId, Read("appAccountToken")))
            return StoreLifecycleResult.RequiresVerification;

        var transactionId = Read("transactionId");
        var productId = Read("productId");

        if (transactionId is null ||
            productId is null ||
            !StoreSubscriptionRules.IsValidTransaction(transactionId) ||
            !transactionId.All(char.IsAsciiDigit) ||
            StoreSubscriptionRules.PlanRank(
                StoreSubscriptionRules.ResolvePlan(productId)) <= 0)
            return StoreLifecycleResult.RequiresVerification;

        var request = new StoreVerificationRequest(
            "Apple",
            productId,
            transactionId);

        var refreshed = await coordinator.CompleteAsync(
            subscription.UserId,
            request,
            ct);

        return refreshed
            ? StoreLifecycleResult.Active
            : StoreLifecycleResult.RequiresVerification;
    }
}
