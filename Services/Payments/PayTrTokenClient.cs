using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using LoyalAnimal.Server.Models;

namespace LoyalAnimal.Server.Services.Payments;

public sealed class PayTrTokenClient
{
    private const int MaxResponseBytes = 16384;

    private readonly HttpClient _http;
    private readonly PayTrTokenRequestBuilder _builder;

    public PayTrTokenClient(
        HttpClient http,
        PayTrTokenRequestBuilder builder)
    {
        _http = http;
        _builder = builder;
    }

    public async Task<string> CreateTokenAsync(
        PaymentTransaction payment,
        PayTrCustomer customer,
        IReadOnlyList<PayTrBasketItem> basket,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var fields = _builder.Build(
            payment, customer, basket);

        using var timeout =
            CancellationTokenSource
                .CreateLinkedTokenSource(ct);

        timeout.CancelAfter(
            PayTrOptions.RequestTimeout);

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            PayTrOptions.TokenEndpoint);

        request.Content =
            new FormUrlEncodedContent(fields);

        using var response = await _http.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            timeout.Token);

        if (response.StatusCode != HttpStatusCode.OK)
            throw new InvalidOperationException(
                "Payment provider request failed.");

        if (response.Content.Headers.ContentLength
            is > MaxResponseBytes)
        {
            throw new InvalidDataException(
                "Payment provider response too large.");
        }

        await using var stream =
            await response.Content.ReadAsStreamAsync(
                timeout.Token);

        using var memory = new MemoryStream();

        var buffer = new byte[4096];

        while (true)
        {
            var count = await stream.ReadAsync(
                buffer.AsMemory(),
                timeout.Token);

            if (count == 0)
                break;

            if (memory.Length + count >
                MaxResponseBytes)
            {
                throw new InvalidDataException(
                    "Payment provider response too large.");
            }

            await memory.WriteAsync(
                buffer.AsMemory(0, count),
                timeout.Token);
        }

        memory.Position = 0;

        using var json =
            await JsonDocument.ParseAsync(
                memory,
                new JsonDocumentOptions
                {
                    MaxDepth = 8
                },
                timeout.Token);

        var root = json.RootElement;

        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("status", out var status) ||
            status.ValueKind != JsonValueKind.String ||
            status.GetString() != "success")
        {
            throw new InvalidOperationException(
                "Payment token was not issued.");
        }

        if (!root.TryGetProperty("token", out var value) ||
            value.ValueKind != JsonValueKind.String)
        {
            throw new InvalidDataException(
                "Invalid payment token response.");
        }

        var token = value.GetString();

        if (string.IsNullOrEmpty(token) ||
            token.Length < 16 ||
            token.Length > 256 ||
            !Regex.IsMatch(
                token,
                @"\A[A-Za-z0-9_-]+\z"))
        {
            throw new InvalidDataException(
                "Invalid payment token.");
        }

        return token;
    }

    public static Uri CreateCheckoutUri(string token)
    {
        if (string.IsNullOrEmpty(token) ||
            token.Length < 16 ||
            token.Length > 256 ||
            !Regex.IsMatch(
                token,
                @"\A[A-Za-z0-9_-]+\z"))
        {
            throw new ArgumentException(
                "Invalid payment token.",
                nameof(token));
        }

        return new Uri(
            "https://www.paytr.com/odeme/guvenli/" +
            token);
    }
}
