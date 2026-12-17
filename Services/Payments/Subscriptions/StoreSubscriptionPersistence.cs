using Microsoft.EntityFrameworkCore;
using LoyalAnimal.Server.Data;
using LoyalAnimal.Server.Models;
using System.Data;

namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public sealed class StoreSubscriptionPersistence(
    AppDbContext db)
{
    internal async Task<bool> SaveAsync(
        int userId,
        StoreVerificationRequest request,
        VerifiedStorePurchase purchase,
        CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;

        if (!StoreSubscriptionRecordRules.CanPersist(
            userId, request, purchase, now))
            return false;

        await using var transaction =
            db.Database.CurrentTransaction is null
                ? await db.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable, ct)
                : null;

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

        var existing = await db.Set<StoreSubscription>()
            .SingleOrDefaultAsync(x =>
                x.Store == purchase.Store &&
                x.Sandbox == purchase.Sandbox &&
                x.TransactionId == purchase.TransactionId,
                ct);

        if (existing is not null)
        {
            if (!StoreRenewalRules.CanUpdate(
                existing,
                purchase,
                userId,
                now))
                return false;

            existing.ExpiresAtUtc =
                purchase.ExpiresAt.UtcDateTime;

            existing.VerifiedAtUtc =
                now.UtcDateTime;
        }
        else
        {
            db.Set<StoreSubscription>().Add(
                new StoreSubscription
                {
                    UserId = userId,
                    Store = purchase.Store,
                    ProductId = purchase.ProductId,
                    TransactionId = purchase.TransactionId,
                    OriginalTransactionId =
                        purchase.OriginalTransactionId,
                    PurchaseTokenHash =
                        purchase.PurchaseTokenHash,
                    PurchasedAtUtc =
                        purchase.PurchasedAt.UtcDateTime,
                    ExpiresAtUtc =
                        purchase.ExpiresAt.UtcDateTime,
                    VerifiedAtUtc = now.UtcDateTime,
                    ProviderVerified = true,
                    Revoked = false,
                    Refunded = false,
                    Sandbox = false
                });
        }

        await db.SaveChangesAsync(ct);
        if (transaction is not null)
            await transaction.CommitAsync(ct);

        return true;
    }
}
