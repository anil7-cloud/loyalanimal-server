using Microsoft.EntityFrameworkCore;
using LoyalAnimal.Server.Data;

namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public sealed class StoreSubscriptionOwnershipService(
    AppDbContext db)
{
    public async Task<bool> ClaimAsync(
        int userId,
        string store,
        bool sandbox,
        string originalTransactionId,
        CancellationToken ct = default)
    {
        if (userId <= 0 ||
            !StoreSubscriptionRules.IsSupportedStore(store) ||
            !StoreSubscriptionRules.IsValidTransaction(
                originalTransactionId))
        {
            return false;
        }

        // Call only after provider verification and account binding.
        var createdAt = DateTime.UtcNow;

        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "StoreSubscriptionOwners"
            (
                "Store",
                "Sandbox",
                "OriginalTransactionId",
                "UserId",
                "CreatedAtUtc"
            )
            VALUES
            (
                {store},
                {sandbox},
                {originalTransactionId},
                {userId},
                {createdAt}
            )
            ON CONFLICT
            (
                "Store",
                "Sandbox",
                "OriginalTransactionId"
            )
            DO NOTHING;
            """, ct);

        var owners = await db.Database.SqlQuery<int>($"""
            SELECT "UserId" AS "Value"
            FROM "StoreSubscriptionOwners"
            WHERE "Store" = {store}
              AND "Sandbox" = {sandbox}
              AND "OriginalTransactionId" = {originalTransactionId}
            """).ToListAsync(ct);

        return owners.Count == 1 &&
               owners[0] == userId;
    }
}
