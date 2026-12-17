using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using LoyalAnimal.Server.Models;

namespace LoyalAnimal.Server.Services.Payments;

public sealed record PayTrVerifiedStatus(
    string MerchantOid,
    long AmountMinor,
    long TotalMinor,
    bool IsTestMode);

public sealed class PayTrStatusClient
{
    private readonly HttpClient _http;
    private readonly PayTrOptions _options;

    public PayTrStatusClient(
        HttpClient http,
        PayTrOptions options)
    {
        _http = http;
        _options = options;
    }

    private static bool TryMoney(
        string? value,
        out long minor)
    {
        minor = 0;

        if (value is null ||
            !Regex.IsMatch(
                value,
                @"\A[0-9]{1,12}([.,][0-9]{1,2})?\z"))
            return false;

        if (!decimal.TryParse(
            value.Replace(',', '.'),
            NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,
            out var amount))
            return false;

        if (amount <= 0)
            return false;

        minor = PayTrPaymentRules.ToMinorUnits(amount);

        return true;
    }

    public async Task<PayTrVerifiedStatus?> QueryAsync(
        PaymentTransaction payment,
        CancellationToken ct = default)
    {
        if (!_options.IsConfigured ||
            payment.Id <= 0 ||
            payment.Provider != "PayTR" ||
            payment.Currency != "TRY" ||
            payment.IsTestMode != _options.TestMode ||
            !PayTrPaymentRules.MatchesEnvironment(
                payment.MerchantOid,
                payment.IsTestMode))
            return null;

        var key = Encoding.UTF8.GetBytes(
            _options.MerchantKey);

        string token;

        try
        {
            var input = Encoding.UTF8.GetBytes(
                _options.MerchantId +
                payment.MerchantOid +
                _options.MerchantSalt);

            try
            {
                token = Convert.ToBase64String(
                    HMACSHA256.HashData(key, input));
            }
            finally
            {
                CryptographicOperations.ZeroMemory(input);
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }

        using var form = new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["merchant_id"] = _options.MerchantId,
                ["merchant_oid"] = payment.MerchantOid,
                ["paytr_token"] = token
            });

        using var timeout =
            CancellationTokenSource
                .CreateLinkedTokenSource(ct);

        timeout.CancelAfter(TimeSpan.FromSeconds(30));

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "https://www.paytr.com/odeme/durum-sorgu")
        {
            Content = form
        };

        using var response = await _http.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            timeout.Token);

        if (response.StatusCode !=
            System.Net.HttpStatusCode.OK)
            return null;

        const int maxBytes = 65536;

        if (response.Content.Headers.ContentLength >
            maxBytes)
            return null;

        await using var stream =
            await response.Content.ReadAsStreamAsync(
                timeout.Token);

        using var buffer = new MemoryStream();

        var chunk = new byte[4096];

        while (true)
        {
            var read = await stream.ReadAsync(
                chunk.AsMemory(),
                timeout.Token);

            if (read == 0)
                break;

            if (buffer.Length + read > maxBytes)
                return null;

            buffer.Write(chunk, 0, read);
        }

        try
        {
            using var json = JsonDocument.Parse(
                buffer.ToArray(),
                new JsonDocumentOptions
                {
                    MaxDepth = 16
                });

            var root = json.RootElement;

            if (root.ValueKind != JsonValueKind.Object)
                return null;

            var fields = new HashSet<string>(
                StringComparer.Ordinal);

            foreach (var field in root.EnumerateObject())
                if (!fields.Add(field.Name))
                    return null;

            string? Read(string name)
            {
                return root.TryGetProperty(
                    name, out var field) &&
                    field.ValueKind == JsonValueKind.String
                    ? field.GetString()
                    : null;
            }

            if (Read("status") != "success")
                return null;

            var currency = Read("currency");

            if (currency != "TL" &&
                currency != "TRY")
                return null;

            var mode = Read("test_mode");

            if (mode != "0" && mode != "1")
                return null;

            bool testMode = mode == "1";

            if (testMode != payment.IsTestMode)
                return null;

            if (!TryMoney(
                    Read("payment_amount"),
                    out var amount) ||
                !TryMoney(
                    Read("payment_total"),
                    out var total))
                return null;

            if (amount != payment.AmountMinor ||
                total != payment.AmountMinor)
                return null;

            if (!root.TryGetProperty(
                    "returns", out var returns) ||
                returns.ValueKind != JsonValueKind.Array ||
                returns.GetArrayLength() != 0)
                return null;

            return new PayTrVerifiedStatus(
                payment.MerchantOid,
                amount,
                total,
                testMode);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
