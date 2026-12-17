using System.Text.Json;

namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public static class AppleRevocationRules
{
    public static string? FindRevokedTransaction(
        JsonElement root,
        string originalTransactionId,
        string bundleId)
    {
        if (!AppleSubscriptionStatusRules.MatchesApplication(
            root, bundleId))
            return null;

        if (!StoreSubscriptionRules.IsValidTransaction(
            originalTransactionId))
            return null;

        if (!root.TryGetProperty("data", out var groups) ||
            groups.ValueKind != JsonValueKind.Array)
            return null;

        string? result = null;
        int matches = 0;

        foreach (var group in groups.EnumerateArray())
        {
            if (group.ValueKind != JsonValueKind.Object ||
                !group.TryGetProperty(
                    "lastTransactions", out var transactions) ||
                transactions.ValueKind != JsonValueKind.Array)
                return null;

            foreach (var item in transactions.EnumerateArray())
            {
                if (AppleSubscriptionStatusRules.ReadString(
                    item, "originalTransactionId")
                    != originalTransactionId)
                    continue;

                matches++;

                if (AppleSubscriptionStatusRules.ReadStatus(item)
                    != 5)
                    return null;

                result = AppleSubscriptionStatusRules.ReadString(
                    item, "signedTransactionInfo");
            }
        }

        return matches == 1 &&
            !string.IsNullOrWhiteSpace(result) &&
            result.Length <= 65536 &&
            result.Split('.').Length == 3
                ? result
                : null;
    }
}
