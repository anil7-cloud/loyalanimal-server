using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public sealed class GoogleStoreApiToken(
    StoreProviderOptions options)
{
    public const string TokenEndpoint =
        "https://oauth2.googleapis.com/token";

    private static string Encode(byte[] data)
        => Convert.ToBase64String(data)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    public string CreateAssertion()
    {
        if (!options.GoogleConfigured)
            throw new InvalidOperationException(
                "Google payment provider is not configured.");

        var now = DateTimeOffset.UtcNow;

        var header = new
        {
            alg = "RS256",
            typ = "JWT"
        };

        var payload = new
        {
            iss = options.GoogleServiceAccountEmail,
            scope = "https://www.googleapis.com/auth/androidpublisher",
            aud = TokenEndpoint,
            iat = now.ToUnixTimeSeconds(),
            exp = now.AddMinutes(10).ToUnixTimeSeconds()
        };

        var unsigned =
            Encode(JsonSerializer.SerializeToUtf8Bytes(header))
            + "." +
            Encode(JsonSerializer.SerializeToUtf8Bytes(payload));

        using var key = RSA.Create();

        key.ImportFromPem(
            options.GooglePrivateKey.Replace("\\n", "\n"));

        if (key.KeySize < 2048)
            throw new CryptographicException(
                "Google signing key is too short.");

        var signature = key.SignData(
            Encoding.UTF8.GetBytes(unsigned),
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);

        return unsigned + "." + Encode(signature);
    }
}
