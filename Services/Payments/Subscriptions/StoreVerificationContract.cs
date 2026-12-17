namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public sealed record StoreVerificationRequest(
    string Store,
    string ProductId,
    string PurchaseReference
);

public sealed record VerifiedStorePurchase(
    string Store,
    string ProductId,
    string TransactionId,
    string OriginalTransactionId,
    string PurchaseTokenHash,
    DateTimeOffset PurchasedAt,
    DateTimeOffset ExpiresAt,
    bool Revoked,
    bool Refunded,
    bool Sandbox
);

public interface IStorePurchaseVerifier
{
    Task<VerifiedStorePurchase?> VerifyAsync(
        int userId,
        StoreVerificationRequest request,
        CancellationToken ct = default);
}

public static class StoreVerificationGuard
{
    public static bool IsValid(
        int userId,
        StoreVerificationRequest? request)
    {
        if (userId <= 0 || request is null)
            return false;

        if (!StoreSubscriptionRules.IsSupportedStore(
                request.Store))
            return false;

        if (StoreSubscriptionRules.ResolvePlan(
                request.ProductId) is null)
            return false;

        var reference = request.PurchaseReference;

        return !string.IsNullOrWhiteSpace(reference)
            && reference.Length <= 4096
            && reference == reference.Trim()
            && !reference.Any(char.IsControl);
    }

    public static bool Matches(
        StoreVerificationRequest request,
        VerifiedStorePurchase purchase,
        DateTimeOffset now,
        bool allowSandbox)
    {
        return purchase.Store == request.Store
            && purchase.ProductId == request.ProductId
            && StoreSubscriptionRules.IsValidTransaction(
                purchase.TransactionId)
            && StoreSubscriptionRules.IsValidTransaction(
                purchase.OriginalTransactionId)
            && purchase.PurchaseTokenHash is
                { Length: 64 }
            && purchase.PurchaseTokenHash.All(
                char.IsAsciiHexDigit)
            && StoreSubscriptionRules.IsActive(
                purchase.PurchasedAt,
                purchase.ExpiresAt,
                now,
                purchase.Revoked,
                purchase.Refunded,
                true,
                purchase.Sandbox,
                allowSandbox);
    }
}
