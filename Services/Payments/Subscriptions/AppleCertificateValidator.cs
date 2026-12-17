using System.Security.Cryptography.X509Certificates;

namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public sealed class AppleCertificateValidator(
    AppleTrustedRoot trustedRoot)
{
    public bool Validate(
        X509Certificate2 leaf,
        X509Certificate2 intermediate)
    {
        using var root = trustedRoot.Load();

        const string appleLeafOid =
            "1.2.840.113635.100.6.11.1";

        const string appleIntermediateOid =
            "1.2.840.113635.100.6.2.1";

        if (!leaf.Extensions.Cast<X509Extension>()
            .Any(x => x.Oid?.Value == appleLeafOid))
            return false;

        if (!intermediate.Extensions.Cast<X509Extension>()
            .Any(x => x.Oid?.Value == appleIntermediateOid))
            return false;

        using var chain = new X509Chain();

        chain.ChainPolicy.TrustMode =
            X509ChainTrustMode.CustomRootTrust;

        chain.ChainPolicy.CustomTrustStore.Add(root);

        chain.ChainPolicy.ExtraStore.Add(intermediate);

        chain.ChainPolicy.RevocationMode =
            X509RevocationMode.Online;

        chain.ChainPolicy.RevocationFlag =
            X509RevocationFlag.ExcludeRoot;

        chain.ChainPolicy.VerificationFlags =
            X509VerificationFlags.NoFlag;

        chain.ChainPolicy.UrlRetrievalTimeout =
            TimeSpan.FromSeconds(10);

        chain.ChainPolicy.DisableCertificateDownloads = true;

        if (!chain.Build(leaf))
            return false;

        if (chain.ChainElements.Count != 3)
            return false;

        return chain.ChainElements[1].Certificate.RawData
                .SequenceEqual(intermediate.RawData)
            && chain.ChainElements[2].Certificate.RawData
                .SequenceEqual(root.RawData);
    }
}
