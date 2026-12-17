using System.Text.Json;
using System.Globalization;

namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public static class GoogleSubscriptionResponse
{
    public static string? ReadString(
        JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object)
            return null;

        return element.TryGetProperty(name, out var value)
            && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    public static DateTimeOffset? ReadDate(
        JsonElement element, string name)
    {
        var value = ReadString(element, name);

        if (value is null)
            return null;

        if (!value.EndsWith("Z", StringComparison.Ordinal))
            return null;

        return DateTimeOffset.TryParse(
            value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal,
            out var date)
            ? date.ToUniversalTime()
            : null;
    }

    public static bool IsEligibleState(string? state)
    {
        return state is
            "SUBSCRIPTION_STATE_ACTIVE" or
            "SUBSCRIPTION_STATE_CANCELED";
    }

    public static bool IsSandbox(JsonElement root)
    {
        return root.ValueKind == JsonValueKind.Object &&
            root.TryGetProperty("testPurchase", out _);
    }

    public static string? ReadAccountId(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty(
                "externalAccountIdentifiers",
                out var identifiers))
            return null;

        return ReadString(
            identifiers,
            "obfuscatedExternalAccountId");
    }

    public static DateTimeOffset? ReadExpiry(
        JsonElement root,
        string productId)
    {
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("lineItems", out var items) ||
            items.ValueKind != JsonValueKind.Array)
            return null;

        DateTimeOffset? expiry = null;

        foreach (var item in items.EnumerateArray())
        {
            if (ReadString(item, "productId") != productId)
                continue;

            var candidate = ReadDate(item, "expiryTime");

            if (candidate is not null &&
                (expiry is null || candidate > expiry))
            {
                expiry = candidate;
            }
        }

        return expiry;
    }
}
