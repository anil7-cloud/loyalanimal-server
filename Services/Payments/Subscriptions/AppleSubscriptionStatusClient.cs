using System.Net.Http.Headers;
using System.Text.Json;

namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public sealed class AppleSubscriptionStatusClient(
    HttpClient http,
    AppleStoreApiToken token)
{
    public async Task<JsonDocument?> GetStatusAsync(
        string transactionId,
        CancellationToken ct = default)
    {
        if (!StoreSubscriptionRules.IsValidTransaction(
            transactionId))
            return null;

        if (!transactionId.All(char.IsAsciiDigit))
            return null;

        var url =
            "https://api.storekit.itunes.apple.com" +
            "/inApps/v1/subscriptions/" +
            Uri.EscapeDataString(transactionId);

        using var request =
            new HttpRequestMessage(HttpMethod.Get, url);

        request.Headers.Authorization =
            new AuthenticationHeaderValue(
                "Bearer", token.Create());

        using var response = await http.SendAsync(
            request, ct);

        if (!response.IsSuccessStatusCode)
            return null;

        using var stream =
            await response.Content.ReadAsStreamAsync(ct);

        return await JsonDocument.ParseAsync(
            stream, cancellationToken: ct);
    }
}
