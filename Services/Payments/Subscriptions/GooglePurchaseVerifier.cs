namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public sealed class GooglePurchaseVerifier(
    GoogleStoreTransactionClient client,
    StoreProviderOptions options,
    StoreAccountBinding binding)
    : IStorePurchaseVerifier
{
    public async Task<VerifiedStorePurchase?> VerifyAsync(
        int userId,
        StoreVerificationRequest request,
        CancellationToken ct = default)
    {
        if (!options.GoogleConfigured ||
            !StoreVerificationGuard.IsValid(userId, request) ||
            request.Store != "Google")
            return null;

        using var document =
            await client.GetSubscriptionAsync(
                request.PurchaseReference, ct);

        if (document is null)
            return null;

        var root = document.RootElement;

        var state =
            GoogleSubscriptionResponse.ReadString(
                root, "subscriptionState");

        if (!GoogleSubscriptionResponse.IsEligibleState(state))
            return null;

        var accountId =
            GoogleSubscriptionResponse.ReadAccountId(root);

        if (!binding.MatchesGoogle(userId, accountId))
            return null;

        if (root.TryGetProperty("linkedPurchaseToken", out _))
            return null;

        var sandbox =
            GoogleSubscriptionResponse.IsSandbox(root);

        if (sandbox)
            return null;

        var purchased =
            GoogleSubscriptionResponse.ReadDate(
                root, "startTime");

        var expiry =
            GoogleSubscriptionResponse.ReadExpiry(
                root, request.ProductId);

        if (purchased is null || expiry is null)
            return null;

        var hash = StorePurchaseSecurity.HashReference(
            request.PurchaseReference);


        if (!GoogleSubscriptionLifecycleRules.HasPaidAccess(
            GoogleSubscriptionResponse.ReadString(
                root, "subscriptionState"),
            expiry.Value,
            DateTimeOffset.UtcNow,
            sandbox))
            return null;

        var purchase = new VerifiedStorePurchase(
            "Google",
            request.ProductId,
            hash,
            hash,
            hash,
            purchased.Value,
            expiry.Value,
            false,
            false,
            sandbox);

        return StoreVerificationGuard.Matches(
            request,
            purchase,
            DateTimeOffset.UtcNow,
            false)
            ? purchase
            : null;
    }
}
