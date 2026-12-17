namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public sealed class StorePurchaseVerifier(
    ApplePurchaseVerifier apple,
    GooglePurchaseVerifier google)
    : IStorePurchaseVerifier
{
    public async Task<VerifiedStorePurchase?> VerifyAsync(
        int userId,
        StoreVerificationRequest request,
        CancellationToken ct = default)
    {
        if (!StoreVerificationGuard.IsValid(userId, request))
            return null;

        return request.Store switch
        {
            "Apple" => await apple.VerifyAsync(
                userId, request, ct),

            "Google" => await google.VerifyAsync(
                userId, request, ct),

            _ => null
        };
    }
}
