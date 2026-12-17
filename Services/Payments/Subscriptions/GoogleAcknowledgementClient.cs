using System.Net.Http.Headers;
using System.Text;

namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public sealed class GoogleAcknowledgementClient(
    HttpClient http,
    GoogleStoreOAuthClient oauth,
    StoreProviderOptions provider,
    GoogleAcknowledgementOptions options)
{
    internal async Task<bool> SendAsync(
        string productId,
        string purchaseToken,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        if (!provider.GoogleConfigured || !options.Enabled)
            return false;

        if (StoreSubscriptionRules.ResolvePlan(productId)
            is null)
            return false;

        if (!StorePurchaseSecurity.IsValidReference(
            purchaseToken))
            return false;

        var accessToken =
            await oauth.GetAccessTokenAsync(ct);

        var url =
            "https://androidpublisher.googleapis.com" +
            "/androidpublisher/v3/applications/" +
            Uri.EscapeDataString(provider.GooglePackageName) +
            "/purchases/subscriptions/" +
            Uri.EscapeDataString(productId) +
            "/tokens/" +
            Uri.EscapeDataString(purchaseToken) +
            ":acknowledge";

        using var request =
            new HttpRequestMessage(HttpMethod.Post, url);

        request.Headers.Authorization =
            new AuthenticationHeaderValue(
                "Bearer", accessToken);

        request.Content = new StringContent(
            "{}",
            Encoding.UTF8,
            "application/json");

        using var response =
            await http.SendAsync(request, ct);

        return response.IsSuccessStatusCode;
    }
}
