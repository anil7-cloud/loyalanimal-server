using Microsoft.EntityFrameworkCore;
using System.Data;

namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public sealed class StorePurchaseCoordinator(
    IStorePurchaseVerifier verifier,
    StoreSubscriptionOwnershipService ownership,
    StoreSubscriptionPersistence persistence,
    LoyalAnimal.Server.Data.AppDbContext db)
{
    public async Task<bool> CompleteAsync(
        int userId,
        StoreVerificationRequest request,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        if (!StoreVerificationGuard.IsValid(
            userId, request))
            return false;

        var purchase = await verifier.VerifyAsync(
            userId, request, ct);

        if (purchase is null)
            return false;

        if (!StoreSubscriptionRecordRules.CanPersist(
            userId,
            request,
            purchase,
            DateTimeOffset.UtcNow))
            return false;

        var expectedHash =
            StorePurchaseSecurity.HashReference(
                request.PurchaseReference);

        if (!StorePurchaseSecurity.FixedEquals(
            expectedHash,
            purchase.PurchaseTokenHash))
            return false;

        if (request.Store == "Apple" &&
            purchase.TransactionId !=
                request.PurchaseReference)
            return false;

        if (request.Store == "Google" &&
            purchase.TransactionId != expectedHash)
            return false;

        await using var transaction =
            await db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, ct);

        var owner = await ownership.ClaimAsync(
            userId,
            purchase.Store,
            purchase.Sandbox,
            purchase.OriginalTransactionId,
            ct);

        if (!owner)
            return false;

        var saved = await persistence.SaveAsync(
            userId, request, purchase, ct);

        if (!saved)
            return false;

        if (new StoreLifecycleOptions().Enabled)
        {
            var references = new StoreReferenceRepository(db);

            var referenceSaved = await references.SaveAsync(
                userId,
                purchase,
                request.PurchaseReference,
                ct);

            if (!referenceSaved)
                return false;
        }

        await transaction.CommitAsync(ct);

        return true;
    }
}
