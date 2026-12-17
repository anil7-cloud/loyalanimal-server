using System.Net.Http.Headers;
using System.Text.Json;

namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public sealed class AppleStoreTransactionClient(
    HttpClient http,
    AppleStoreApiToken token)
{
    public async Task<string?> GetSignedTransactionAsync(
        string transactionId,
        bool sandbox,
        CancellationToken ct = default)
    {
        if (!StoreSubscriptionRules.IsValidTransaction(
            transactionId))
            return null;

        if (!transactionId.All(char.IsAsciiDigit))
            return null;

        var host = sandbox
            ? "https://api.storekit-sandbox.itunes.apple.com"
            : "https://api.storekit.itunes.apple.com";

        var url = host +
            "/inApps/v1/transactions/" +
            Uri.EscapeDataString(transactionId);

        using var request =
            new HttpRequestMessage(HttpMethod.Get, url);

        request.Headers.Authorization =
            new AuthenticationHeaderValue(
                "Bearer", token.Create());

        using var response =
            await http.SendAsync(request, ct);

        if (!response.IsSuccessStatusCode)
            return null;

        using var stream =
            await response.Content.ReadAsStreamAsync(ct);

        using var json =
            await JsonDocument.ParseAsync(
                stream, cancellationToken: ct);

        if (!json.RootElement.TryGetProperty(
            "signedTransactionInfo", out var signed))
            return null;

        if (signed.ValueKind != JsonValueKind.String)
            return null;

        var value = signed.GetString();

        if (string.IsNullOrWhiteSpace(value)
            || value.Length > 65536
            || value.Split('.').Length != 3)
            return null;

        return value;
    }
}
