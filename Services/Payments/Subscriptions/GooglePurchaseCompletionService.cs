using Microsoft.EntityFrameworkCore;
using LoyalAnimal.Server.Data;
using LoyalAnimal.Server.Models;

namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public sealed class GooglePurchaseCompletionService(
    AppDbContext db,
    GoogleStoreTransactionClient client,
    GoogleAcknowledgementClient acknowledgement,
    GoogleAcknowledgementOptions options,
    StoreAccountBinding binding,
    GooglePaymentConfirmationService confirmation)
{
    internal async Task<bool> CompleteAsync(
        int userId,
        StoreVerificationRequest request,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        if (!options.Enabled ||
            !StoreVerificationGuard.IsValid(userId, request) ||
            request.Store != "Google")
            return false;

        if (db.Database.CurrentTransaction is not null)
            return false;

        var hash = StorePurchaseSecurity.HashReference(
            request.PurchaseReference);

        var now = DateTime.UtcNow;

        var purchase = await db.Set<StoreSubscription>()
            .AsNoTracking()
            .SingleOrDefaultAsync(x =>
                x.UserId == userId &&
                x.Store == "Google" &&
                x.ProductId == request.ProductId &&
                x.TransactionId == hash &&
                x.PurchaseTokenHash == hash &&
                x.ProviderVerified &&
                !x.Sandbox &&
                !x.Revoked &&
                !x.Refunded &&
                x.PurchasedAtUtc <= now &&
                x.ExpiresAtUtc > now, ct);

        if (purchase is null)
            return false;

        var owners = await db.Database.SqlQuery<int>($"""
            SELECT "UserId" AS "Value"
            FROM "StoreSubscriptionOwners"
            WHERE "Store" = {purchase.Store}
              AND "Sandbox" = {purchase.Sandbox}
              AND "OriginalTransactionId" =
                  {purchase.OriginalTransactionId}
            """).ToListAsync(ct);

        if (owners.Count != 1 || owners[0] != userId)
            return false;

        using var document =
            await client.GetSubscriptionAsync(
                request.PurchaseReference, ct);

        if (document is null)
            return false;

        var root = document.RootElement;

        if (GoogleSubscriptionResponse.IsSandbox(root))
            return false;

        if (GoogleSubscriptionLifecycleRules
            .HasLinkedPurchase(root))
            return false;

        var accountId =
            GoogleSubscriptionResponse.ReadAccountId(root);

        if (!binding.MatchesGoogle(userId, accountId))
            return false;

        var expiry = GoogleSubscriptionResponse.ReadExpiry(
            root, request.ProductId);

        var state = GoogleSubscriptionResponse.ReadString(
            root, "subscriptionState");

        if (expiry is null ||
            !GoogleSubscriptionLifecycleRules.HasPaidAccess(
                state,
                expiry.Value,
                DateTimeOffset.UtcNow,
                false))
            return false;

        var acknowledgementState =
            GoogleSubscriptionResponse.ReadString(
                root, "acknowledgementState");

        if (GoogleAcknowledgementRules.IsAcknowledged(
            acknowledgementState))
            return await confirmation.ConfirmAsync(
                userId, hash, ct);

        if (!GoogleAcknowledgementRules.CanAcknowledge(
            request.ProductId,
            request.PurchaseReference,
            acknowledgementState,
            providerVerified: true,
            ownershipVerified: true,
            persisted: true,
            sandbox: false))
            return false;

        var acknowledged =
            await acknowledgement.SendAsync(
                request.ProductId,
                request.PurchaseReference,
                ct);

        if (!acknowledged)
            return false;

        return await confirmation.ConfirmAsync(
            userId, hash, ct);
    }
}
