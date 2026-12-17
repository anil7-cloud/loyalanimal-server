using Microsoft.EntityFrameworkCore;
using LoyalAnimal.Server.Data;
using LoyalAnimal.Server.Models;
using System.Security.Cryptography;

namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public sealed class StoreReferenceRepository(
    AppDbContext db)
{
    internal async Task<bool> SaveAsync(
        int userId,
        VerifiedStorePurchase purchase,
        string reference,
        CancellationToken ct = default)
    {
        if (userId <= 0 ||
            purchase.Sandbox ||
            purchase.Revoked ||
            purchase.Refunded ||
            !StorePurchaseSecurity.IsValidReference(reference) ||
            db.Database.CurrentTransaction is null)
            return false;

        if (!StorePurchaseSecurity.FixedEquals(
            StorePurchaseSecurity.HashReference(reference),
            purchase.PurchaseTokenHash))
            return false;

        var persisted = await db.Set<StoreSubscription>()
            .AsNoTracking()
            .AnyAsync(x =>
                x.UserId == userId &&
                x.Store == purchase.Store &&
                x.TransactionId == purchase.TransactionId &&
                x.PurchaseTokenHash == purchase.PurchaseTokenHash &&
                x.ProviderVerified &&
                !x.Revoked &&
                !x.Refunded &&
                !x.Sandbox, ct);

        if (!persisted)
            return false;

        var key = new StoreLifecycleOptions()
            .ReadEncryptionKey();

        if (key is null)
            return false;

        try
        {
            var protection =
                new StoreReferenceProtection(key);

            var encrypted = protection.Protect(
                userId,
                purchase.Store,
                purchase.TransactionId,
                reference);

            var changed =
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO "StorePurchaseReferences"
                    ("Store", "TransactionId", "UserId",
                     "ProtectedReference")
                    VALUES (
                        {purchase.Store},
                        {purchase.TransactionId},
                        {userId},
                        {encrypted}
                    )
                    ON CONFLICT ("Store", "TransactionId")
                    DO UPDATE SET
                        "ProtectedReference" =
                            EXCLUDED."ProtectedReference"
                    WHERE "StorePurchaseReferences"."UserId" =
                        EXCLUDED."UserId";
                    """, ct);

            return changed == 1;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    internal async Task<string?> ReadAsync(
        int userId,
        string store,
        string transactionId,
        CancellationToken ct = default)
    {
        if (userId <= 0 ||
            !StoreSubscriptionRules.IsSupportedStore(store) ||
            !StoreSubscriptionRules.IsValidTransaction(transactionId))
            return null;

        var key = new StoreLifecycleOptions()
            .ReadEncryptionKey();

        if (key is null)
            return null;

        try
        {
            var rows = await db.Database.SqlQuery<string>($"""
                SELECT "ProtectedReference" AS "Value"
                FROM "StorePurchaseReferences"
                WHERE "Store" = {store}
                  AND "TransactionId" = {transactionId}
                  AND "UserId" = {userId}
                """).ToListAsync(ct);

            if (rows.Count != 1)
                return null;

            var reference =
                new StoreReferenceProtection(key)
                    .Unprotect(
                        userId,
                        store,
                        transactionId,
                        rows[0]);

            if (reference is null)
                return null;

            var hash =
                StorePurchaseSecurity.HashReference(reference);

            var valid = await db.Set<StoreSubscription>()
                .AsNoTracking()
                .AnyAsync(x =>
                    x.UserId == userId &&
                    x.Store == store &&
                    x.TransactionId == transactionId &&
                    x.PurchaseTokenHash == hash &&
                    x.ProviderVerified &&
                    !x.Revoked &&
                    !x.Refunded &&
                    !x.Sandbox, ct);

            return valid ? reference : null;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }
}
