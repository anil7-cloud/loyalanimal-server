using System.Net.Http.Headers;
using System.Text.Json;

namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public sealed class GoogleStoreTransactionClient(
    HttpClient http,
    GoogleStoreOAuthClient oauth,
    StoreProviderOptions options)
{
    public async Task<JsonDocument?> GetSubscriptionAsync(
        string purchaseToken,
        CancellationToken ct = default)
    {
        if (!options.GoogleConfigured)
            return null;

        if (!StorePurchaseSecurity.IsValidReference(
            purchaseToken))
            return null;

        var accessToken =
            await oauth.GetAccessTokenAsync(ct);

        var url =
            "https://androidpublisher.googleapis.com" +
            "/androidpublisher/v3/applications/" +
            Uri.EscapeDataString(options.GooglePackageName) +
            "/purchases/subscriptionsv2/tokens/" +
            Uri.EscapeDataString(purchaseToken);

        using var request =
            new HttpRequestMessage(HttpMethod.Get, url);

        request.Headers.Authorization =
            new AuthenticationHeaderValue(
                "Bearer", accessToken);

        using var response =
            await http.SendAsync(request, ct);

        if (!response.IsSuccessStatusCode)
            return null;

        using var stream =
            await response.Content.ReadAsStreamAsync(ct);

        return await JsonDocument.ParseAsync(
            stream, cancellationToken: ct);
    }
}
