using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;

namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public sealed class AppleJwsVerifier(
    AppleCertificateValidator certificates)
{
    public JsonDocument? Verify(string? signedData)
    {
        if (string.IsNullOrWhiteSpace(signedData) ||
            signedData.Length > 65536)
            return null;

        try
        {
            var parts = signedData.Split('.');

            if (parts.Length != 3)
                return null;

            using var header = JsonDocument.Parse(
                StoreBase64Url.Decode(parts[0]));

            var root = header.RootElement;

            if (root.ValueKind != JsonValueKind.Object)
                return null;

            if (!root.TryGetProperty("alg", out var alg) ||
                alg.ValueKind != JsonValueKind.String ||
                alg.GetString() != "ES256")
                return null;

            if (root.TryGetProperty("crit", out _) ||
                root.TryGetProperty("jku", out _) ||
                root.TryGetProperty("x5u", out _) ||
                root.TryGetProperty("b64", out _))
                return null;

            if (!root.TryGetProperty("x5c", out var chain) ||
                chain.ValueKind != JsonValueKind.Array ||
                chain.GetArrayLength() != 3)
                return null;

            using var leaf = ReadCertificate(chain[0]);

            using var intermediate =
                ReadCertificate(chain[1]);

            using var suppliedRoot =
                ReadCertificate(chain[2]);

            if (!certificates.Validate(leaf, intermediate))
                return null;

            using var key = leaf.GetECDsaPublicKey();

            if (key is null || key.KeySize != 256)
                return null;

            var signature =
                StoreBase64Url.Decode(parts[2]);

            if (signature.Length != 64)
                return null;

            var message = Encoding.UTF8.GetBytes(
                parts[0] + "." + parts[1]);

            if (!key.VerifyData(
                message,
                signature,
                HashAlgorithmName.SHA256,
                DSASignatureFormat
                    .IeeeP1363FixedFieldConcatenation))
                return null;

            return JsonDocument.Parse(
                StoreBase64Url.Decode(parts[1]));
        }
        catch (Exception ex) when (
            ex is FormatException ||
            ex is JsonException ||
            ex is CryptographicException ||
            ex is ArgumentException ||
            ex is InvalidOperationException)
        {
            return null;
        }
    }

    private static X509Certificate2 ReadCertificate(
        JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.String)
            throw new FormatException();

        var encoded = value.GetString();

        if (string.IsNullOrWhiteSpace(encoded) ||
            encoded.Length > 16384)
            throw new FormatException();

        return new X509Certificate2(
            Convert.FromBase64String(encoded));
    }
}
