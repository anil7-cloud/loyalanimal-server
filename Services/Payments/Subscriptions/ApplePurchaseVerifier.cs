using System.Text.Json;

namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public sealed class ApplePurchaseVerifier(
    AppleStoreTransactionClient client,
    AppleJwsVerifier jws,
    StoreProviderOptions options,
    StoreAccountBinding binding,
    AppleCurrentSubscriptionVerifier current)
    : IStorePurchaseVerifier
{
    public async Task<VerifiedStorePurchase?> VerifyAsync(
        int userId,
        StoreVerificationRequest request,
        CancellationToken ct = default)
    {
        if (!options.AppleConfigured ||
            !StoreVerificationGuard.IsValid(userId, request) ||
            request.Store != "Apple")
            return null;

        var signed = await client.GetSignedTransactionAsync(
            request.PurchaseReference,
            false,
            ct);

        using var document = jws.Verify(signed);

        if (document is null)
            return null;

        var root = document.RootElement;

        if (root.ValueKind != JsonValueKind.Object)
            return null;

        if (Read(root, "bundleId") != options.AppleBundleId ||
            Read(root, "environment") != "Production" ||
            Read(root, "productId") != request.ProductId ||
            Read(root, "transactionId") != request.PurchaseReference ||
            Read(root, "type") != "Auto-Renewable Subscription")
            return null;

        if (!binding.MatchesApple(
            userId, Read(root, "appAccountToken")))
            return null;

        if (root.TryGetProperty("revocationDate", out _) ||
            root.TryGetProperty("revocationReason", out _))
            return null;

        if (root.TryGetProperty("isUpgraded", out var upgraded) &&
            upgraded.ValueKind != JsonValueKind.False)
            return null;

        var transaction = Read(root, "transactionId");
        var original = Read(root, "originalTransactionId");

        if (!StoreSubscriptionRules.IsValidTransaction(transaction) ||
            !StoreSubscriptionRules.IsValidTransaction(original))
            return null;

        var purchased = ReadDate(root, "purchaseDate");
        var expiry = ReadDate(root, "expiresDate");

        if (purchased is null || expiry is null)
            return null;

        var purchase = new VerifiedStorePurchase(
            "Apple",
            request.ProductId,
            transaction!,
            original!,
            StorePurchaseSecurity.HashReference(
                request.PurchaseReference),
            purchased.Value,
            expiry.Value,
            false,
            false,
            false);

        if (!await current.IsCurrentAsync(
            userId, purchase, ct))
            return null;

        return StoreVerificationGuard.Matches(
            request,
            purchase,
            DateTimeOffset.UtcNow,
            false)
            ? purchase
            : null;
    }

    private static string? Read(
        JsonElement root, string name)
    {
        return root.TryGetProperty(name, out var value) &&
            value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    private static DateTimeOffset? ReadDate(
        JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var value) ||
            value.ValueKind != JsonValueKind.Number ||
            !value.TryGetInt64(out var milliseconds))
            return null;

        try
        {
            return DateTimeOffset.FromUnixTimeMilliseconds(
                milliseconds);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }
}
