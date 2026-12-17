using System.Text.Json;

namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public sealed class AppleCurrentSubscriptionVerifier(
    AppleSubscriptionStatusClient client,
    AppleJwsVerifier jws,
    StoreProviderOptions options,
    StoreAccountBinding binding)
{
    public async Task<bool> IsCurrentAsync(
        int userId,
        VerifiedStorePurchase purchase,
        CancellationToken ct = default)
    {
        if (!options.AppleConfigured ||
            userId <= 0 ||
            purchase.Store != "Apple" ||
            purchase.Sandbox ||
            purchase.Revoked ||
            purchase.Refunded)
            return false;

        using var status = await client.GetStatusAsync(
            purchase.OriginalTransactionId, ct);

        if (status is null)
            return false;

        var signed =
            AppleSubscriptionStatusRules
                .FindActiveTransaction(
                    status.RootElement,
                    purchase.OriginalTransactionId,
                    options.AppleBundleId);

        if (signed is null)
            return false;

        using var verified = jws.Verify(signed);

        if (verified is null)
            return false;

        var root = verified.RootElement;

        string? Read(string name) =>
            AppleSubscriptionStatusRules.ReadString(
                root, name);

        if (Read("bundleId") != options.AppleBundleId ||
            Read("environment") != "Production" ||
            Read("productId") != purchase.ProductId ||
            Read("transactionId") != purchase.TransactionId ||
            Read("originalTransactionId") !=
                purchase.OriginalTransactionId ||
            Read("type") != "Auto-Renewable Subscription")
            return false;

        if (!binding.MatchesApple(
            userId, Read("appAccountToken")))
            return false;

        if (root.TryGetProperty("revocationDate", out _) ||
            root.TryGetProperty("revocationReason", out _))
            return false;

        if (root.TryGetProperty("isUpgraded", out var upgraded)
            && upgraded.ValueKind != JsonValueKind.False)
            return false;

        if (!root.TryGetProperty("expiresDate", out var expiry)
            || expiry.ValueKind != JsonValueKind.Number
            || !expiry.TryGetInt64(out var milliseconds))
            return false;

        try
        {
            var expiresAt =
                DateTimeOffset.FromUnixTimeMilliseconds(
                    milliseconds);

            return expiresAt == purchase.ExpiresAt
                && expiresAt > DateTimeOffset.UtcNow;
        }
        catch (ArgumentOutOfRangeException)
        {
            return false;
        }
    }
}
