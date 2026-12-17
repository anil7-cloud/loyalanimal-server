using Microsoft.EntityFrameworkCore;
using LoyalAnimal.Server.Data;
using LoyalAnimal.Server.Models;

namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public sealed class GooglePaymentConfirmationService(
    AppDbContext db)
{
    internal async Task<bool> ConfirmAsync(
        int userId,
        string transactionId,
        CancellationToken ct = default)
    {
        if (userId <= 0 ||
            transactionId is not { Length: 64 } ||
            !transactionId.All(char.IsAsciiHexDigit))
            return false;

        var now = DateTime.UtcNow;

        var purchase = await db.Set<StoreSubscription>()
            .AsNoTracking()
            .SingleOrDefaultAsync(x =>
                x.UserId == userId &&
                x.Store == "Google" &&
                x.TransactionId == transactionId &&
                x.PurchaseTokenHash == transactionId &&
                x.ProviderVerified &&
                !x.Revoked &&
                !x.Refunded &&
                !x.Sandbox &&
                x.PurchasedAtUtc <= now &&
                x.ExpiresAtUtc > now, ct);

        if (purchase is null)
            return false;

        var owners = await db.Database.SqlQuery<int>($"""
            SELECT "UserId" AS "Value"
            FROM "StoreSubscriptionOwners"
            WHERE "Store" = 'Google'
              AND "Sandbox" = {false}
              AND "OriginalTransactionId" =
                  {purchase.OriginalTransactionId}
            """).ToListAsync(ct);

        if (owners.Count != 1 || owners[0] != userId)
            return false;

        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "GooglePaymentConfirmations"
            ("TransactionId", "UserId", "ConfirmedAtUtc")
            VALUES ({transactionId}, {userId}, {now})
            ON CONFLICT ("TransactionId") DO NOTHING;
            """, ct);

        return await IsConfirmedAsync(
            userId, transactionId, ct);
    }

    public async Task<bool> IsConfirmedAsync(
        int userId,
        string transactionId,
        CancellationToken ct = default)
    {
        if (userId <= 0 ||
            !StoreSubscriptionRules.IsValidTransaction(
                transactionId))
            return false;

        var owners = await db.Database.SqlQuery<int>($"""
            SELECT "UserId" AS "Value"
            FROM "GooglePaymentConfirmations"
            WHERE "TransactionId" = {transactionId}
            """).ToListAsync(ct);

        return owners.Count == 1 && owners[0] == userId;
    }
}
