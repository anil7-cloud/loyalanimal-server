using System.Net;
using System.Net.Http.Headers;

namespace LoyalAnimal.Server.Services.Payments.Shopier;

public sealed class ShopierApiClient
{
    private readonly ShopierOptions options = new();

    public Task<HttpStatusCode> CheckProductsAsync(
        CancellationToken ct = default)
        => CheckAsync("products", ct);

    public Task<HttpStatusCode> CheckOrdersAsync(
        CancellationToken ct = default)
        => CheckAsync("orders", ct);

    private async Task<HttpStatusCode> CheckAsync(
        string endpoint,
        CancellationToken ct)
    {
        if (!options.IsConfigured)
            throw new InvalidOperationException(
                "Shopier is not configured.");

        using var handler = new HttpClientHandler
        {
            AllowAutoRedirect = false
        };

        using var client = new HttpClient(handler)
        {
            BaseAddress = new Uri(options.ApiBaseUrl),
            Timeout = options.Timeout
        };

        using var request = new HttpRequestMessage(
            HttpMethod.Get, endpoint);

        request.Headers.Authorization =
            new AuthenticationHeaderValue(
                "Bearer", options.AccessToken);

        request.Headers.Accept.Add(
            new MediaTypeWithQualityHeaderValue(
                "application/json"));

        using var response = await client.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            ct);

        return response.StatusCode;
    }
}
