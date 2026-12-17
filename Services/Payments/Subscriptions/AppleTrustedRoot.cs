using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public sealed class AppleTrustedRoot
{
    public X509Certificate2 Load()
    {
        var path = Environment.GetEnvironmentVariable(
            "APPLE_ROOT_CERTIFICATE_PATH");

        var expected = Environment.GetEnvironmentVariable(
            "APPLE_ROOT_CERTIFICATE_SHA256");

        if (string.IsNullOrWhiteSpace(path) ||
            string.IsNullOrWhiteSpace(expected))
        {
            throw new InvalidOperationException(
                "Apple trusted root is not configured.");
        }

        if (expected.Length != 64 ||
            !expected.All(char.IsAsciiHexDigit))
        {
            throw new InvalidOperationException(
                "Invalid Apple root fingerprint.");
        }

        var certificate = new X509Certificate2(path);

        var actual = Convert.ToHexString(
            SHA256.HashData(certificate.RawData));

        if (!StorePurchaseSecurity.FixedEquals(
            actual.ToUpperInvariant(),
            expected.ToUpperInvariant()))
        {
            certificate.Dispose();

            throw new CryptographicException(
                "Apple root fingerprint mismatch.");
        }

        return certificate;
    }
}
