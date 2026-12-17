using LoyalAnimal.Server.Models;
using System.Text.Json;

namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public sealed class AppleRevocationVerifier(
    AppleJwsVerifier jws,
    StoreProviderOptions options,
    StoreAccountBinding binding)
{
    public bool Verify(
        StoreSubscription subscription,
        JsonElement status)
    {
        if (!options.AppleConfigured ||
            subscription.UserId <= 0 ||
            subscription.Store != "Apple" ||
            !subscription.ProviderVerified ||
            subscription.Sandbox)
            return false;

        var signed = AppleRevocationRules
            .FindRevokedTransaction(
                status,
                subscription.OriginalTransactionId,
                options.AppleBundleId);

        if (signed is null)
            return false;

        using var document = jws.Verify(signed);

        if (document is null)
            return false;

        var root = document.RootElement;

        string? Read(string name) =>
            AppleSubscriptionStatusRules.ReadString(
                root, name);

        if (Read("bundleId") != options.AppleBundleId ||
            Read("environment") != "Production" ||
            Read("productId") != subscription.ProductId ||
            Read("transactionId") != subscription.TransactionId ||
            Read("originalTransactionId") !=
                subscription.OriginalTransactionId ||
            Read("type") != "Auto-Renewable Subscription")
            return false;

        if (!binding.MatchesApple(
            subscription.UserId,
            Read("appAccountToken")))
            return false;

        if (!root.TryGetProperty(
            "revocationDate", out var date) ||
            date.ValueKind != JsonValueKind.Number ||
            !date.TryGetInt64(out var milliseconds))
            return false;

        try
        {
            var revokedAt =
                DateTimeOffset.FromUnixTimeMilliseconds(
                    milliseconds);

            return revokedAt.UtcDateTime >=
                subscription.PurchasedAtUtc &&
                revokedAt <= DateTimeOffset.UtcNow;
        }
        catch (ArgumentOutOfRangeException)
        {
            return false;
        }
    }
}
