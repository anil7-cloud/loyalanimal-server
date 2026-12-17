using System.Text.Json;

namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public sealed class GoogleStoreOAuthClient(
    HttpClient http,
    GoogleStoreApiToken token)
{
    public async Task<string> GetAccessTokenAsync(
        CancellationToken ct = default)
    {
        using var content = new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["grant_type"] =
                    "urn:ietf:params:oauth:grant-type:jwt-bearer",

                ["assertion"] = token.CreateAssertion()
            });

        using var response = await http.PostAsync(
            GoogleStoreApiToken.TokenEndpoint,
            content,
            ct);

        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException(
                "Google OAuth request rejected.");

        using var stream =
            await response.Content.ReadAsStreamAsync(ct);

        using var json =
            await JsonDocument.ParseAsync(
                stream, cancellationToken: ct);

        var root = json.RootElement;

        if (!root.TryGetProperty("access_token", out var access)
            || access.ValueKind != JsonValueKind.String)
        {
            throw new InvalidOperationException(
                "Google OAuth response is invalid.");
        }

        if (!root.TryGetProperty("token_type", out var type)
            || type.ValueKind != JsonValueKind.String
            || !string.Equals(
                type.GetString(),
                "Bearer",
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Google OAuth token type is invalid.");
        }

        var value = access.GetString();

        if (!StorePurchaseSecurity.IsValidReference(value))
            throw new InvalidOperationException(
                "Google OAuth access token is invalid.");

        return value!;
    }
}
