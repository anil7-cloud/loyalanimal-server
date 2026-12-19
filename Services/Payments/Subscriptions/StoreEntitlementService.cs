using Microsoft.EntityFrameworkCore;
using LoyalAnimal.Server.Data;
using LoyalAnimal.Server.Models;

namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public sealed class StoreEntitlementService(
    AppDbContext db)
{
    public async Task<string> GetPlanAsync(
        int userId,
        CancellationToken ct = default)
    {
        if (userId <= 0)
            return "Free";

        var now = DateTime.UtcNow;

        var subscriptions = await db.Set<StoreSubscription>()
            .AsNoTracking()
            .Where(x =>
                x.UserId == userId &&
                x.ProviderVerified &&
                !x.Revoked &&
                !x.Refunded &&
                !x.Sandbox &&
                x.PurchasedAtUtc <= now &&
                x.ExpiresAtUtc > now &&
                x.ExpiresAtUtc > x.PurchasedAtUtc)
            .ToListAsync(ct);


        var enforceFreshness = string.Equals(
            Environment.GetEnvironmentVariable(
                "STORE_FRESHNESS_ENFORCEMENT_ENABLED"),
            "true",
            StringComparison.OrdinalIgnoreCase);

        if (enforceFreshness)
        {
            subscriptions = subscriptions.Where(x =>
                StoreVerificationFreshness.CanGrantAccess(
                    x.PurchasedAtUtc,
                    x.ExpiresAtUtc,
                    x.VerifiedAtUtc.Kind == DateTimeKind.Unspecified
                        ? DateTime.SpecifyKind(
                            x.VerifiedAtUtc, DateTimeKind.Utc)
                        : x.VerifiedAtUtc,
                    now,
                    x.ProviderVerified,
                    x.Revoked,
                    x.Refunded,
                    x.Sandbox))
                .ToList();
        }

        var plan = "Free";

        foreach (var subscription in subscriptions)
        {
            if (!StoreSubscriptionRules.IsSupportedStore(
                subscription.Store))
                continue;

            var owners = await db.Database.SqlQuery<int>($"""
                SELECT "UserId" AS "Value"
                FROM "StoreSubscriptionOwners"
                WHERE "Store" = {subscription.Store}
                  AND "Sandbox" = {subscription.Sandbox}
                  AND "OriginalTransactionId" =
                      {subscription.OriginalTransactionId}
                """).ToListAsync(ct);

            if (owners.Count != 1 || owners[0] != userId)
                continue;


            if (subscription.Store == "Google")
            {
                var confirmedOwners =
                    await db.Database.SqlQuery<int>($"""
                        SELECT "UserId" AS "Value"
                        FROM "GooglePaymentConfirmations"
                        WHERE "TransactionId" =
                            {subscription.TransactionId}
                        """).ToListAsync(ct);

                if (confirmedOwners.Count != 1 ||
                    confirmedOwners[0] != userId)
                    continue;
            }

            var candidate =
                StoreSubscriptionRules.ResolvePlan(
                    subscription.ProductId);

            if (StoreSubscriptionRules.PlanRank(candidate) >
                StoreSubscriptionRules.PlanRank(plan))
            {
                plan = candidate!;
            }
        }

        return plan;
    }

    public async Task<bool> IsPremiumAsync(
        int userId,
        CancellationToken ct = default)
    {
        var plan = await GetPlanAsync(userId, ct);

        return StoreSubscriptionRules.PlanRank(plan) > 0;
    }
}
