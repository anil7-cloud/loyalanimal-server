using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public sealed class AppleStoreApiToken(
    StoreProviderOptions options)
{
    private static string Encode(byte[] data)
        => Convert.ToBase64String(data)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    public string Create()
    {
        if (!options.AppleConfigured)
            throw new InvalidOperationException(
                "Apple payment provider is not configured.");

        var now = DateTimeOffset.UtcNow;

        var header = new
        {
            alg = "ES256",
            kid = options.AppleKeyId,
            typ = "JWT"
        };

        var payload = new
        {
            iss = options.AppleIssuerId,
            iat = now.ToUnixTimeSeconds(),
            exp = now.AddMinutes(5).ToUnixTimeSeconds(),
            aud = "appstoreconnect-v1",
            bid = options.AppleBundleId
        };

        var unsigned =
            Encode(JsonSerializer.SerializeToUtf8Bytes(header))
            + "." +
            Encode(JsonSerializer.SerializeToUtf8Bytes(payload));

        using var key = ECDsa.Create();

        key.ImportFromPem(
            options.ApplePrivateKey.Replace("\\n", "\n"));

        if (key.KeySize != 256)
            throw new CryptographicException(
                "Invalid Apple signing key.");

        var signature = key.SignData(
            Encoding.UTF8.GetBytes(unsigned),
            HashAlgorithmName.SHA256,
            DSASignatureFormat.IeeeP1363FixedFieldConcatenation);

        return unsigned + "." + Encode(signature);
    }
}
