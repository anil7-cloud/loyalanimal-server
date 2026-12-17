using System.Security.Claims;
using LoyalAnimal.Server.Security;

namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public sealed class StorePremiumAccess(
    StoreEntitlementService entitlements)
{
    public async Task<bool> HasAccessAsync(
        ClaimsPrincipal principal,
        string requiredPlan,
        CancellationToken ct = default)
    {
        var userId =
            AuthenticatedUser.GetUserId(principal);

        if (userId is null || userId <= 0)
            return false;

        var requiredRank =
            StoreSubscriptionRules.PlanRank(requiredPlan);

        if (requiredRank <= 0)
            return false;

        var currentPlan =
            await entitlements.GetPlanAsync(
                userId.Value, ct);

        return StoreSubscriptionRules.PlanRank(
            currentPlan) >= requiredRank;
    }
}
