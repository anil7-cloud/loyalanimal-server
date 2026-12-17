using System.Text.Json;

namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public static class AppleSubscriptionStatusRules
{
    public static bool IsActive(int status)
        => status == 1;

    public static bool IsExpired(int status)
        => status == 2;

    public static bool IsBillingRetry(int status)
        => status == 3;

    public static bool IsGracePeriod(int status)
        => status == 4;

    public static bool IsRevoked(int status)
        => status == 5;

    public static string? ReadString(
        JsonElement root,
        string name)
    {
        if (root.ValueKind != JsonValueKind.Object)
            return null;

        return root.TryGetProperty(name, out var value)
            && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    public static int? ReadStatus(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
            return null;

        if (!root.TryGetProperty("status", out var value))
            return null;

        if (value.ValueKind != JsonValueKind.Number)
            return null;

        return value.TryGetInt32(out var status)
            ? status
            : null;
    }

    public static bool MatchesApplication(
        JsonElement root,
        string bundleId)
    {
        return !string.IsNullOrWhiteSpace(bundleId)
            && ReadString(root, "bundleId") == bundleId
            && ReadString(root, "environment")
                == "Production";
    }

    public static string? FindActiveTransaction(
        JsonElement root,
        string originalTransactionId,
        string bundleId)
    {
        if (!MatchesApplication(root, bundleId))
            return null;

        if (!StoreSubscriptionRules.IsValidTransaction(
            originalTransactionId))
            return null;

        if (!root.TryGetProperty("data", out var groups)
            || groups.ValueKind != JsonValueKind.Array)
            return null;

        string? result = null;
        int matches = 0;

        foreach (var group in groups.EnumerateArray())
        {
            if (group.ValueKind != JsonValueKind.Object)
                return null;

            if (!group.TryGetProperty(
                "lastTransactions", out var transactions)
                || transactions.ValueKind !=
                    JsonValueKind.Array)
                return null;

            foreach (var item in transactions.EnumerateArray())
            {
                if (ReadString(
                    item, "originalTransactionId")
                    != originalTransactionId)
                    continue;

                matches++;

                if (ReadStatus(item) != 1)
                    return null;

                var signed = ReadString(
                    item, "signedTransactionInfo");

                if (string.IsNullOrWhiteSpace(signed)
                    || signed.Length > 65536
                    || signed.Split('.').Length != 3)
                    return null;

                result = signed;
            }
        }

        return matches == 1 ? result : null;
    }
}
