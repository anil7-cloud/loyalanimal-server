namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public sealed class StoreProviderOptions
{
    private static string Read(string key)
        => Environment.GetEnvironmentVariable(key)?.Trim() ?? "";

    private static bool Flag(string key)
        => string.Equals(
            Read(key),
            "true",
            StringComparison.OrdinalIgnoreCase);

    public bool AppleEnabled => Flag("APPLE_PAYMENT_ENABLED");

    public bool GoogleEnabled => Flag("GOOGLE_PAYMENT_ENABLED");

    public string AppleIssuerId => Read("APPLE_ISSUER_ID");

    public string AppleKeyId => Read("APPLE_KEY_ID");

    public string ApplePrivateKey => Read("APPLE_PRIVATE_KEY");

    public string AppleBundleId => Read("APPLE_BUNDLE_ID");

    public string GooglePackageName => Read("GOOGLE_PACKAGE_NAME");

    public string GoogleServiceAccountEmail =>
        Read("GOOGLE_SERVICE_ACCOUNT_EMAIL");

    public string GooglePrivateKey =>
        Read("GOOGLE_PRIVATE_KEY");

    public bool AppleConfigured =>
        AppleEnabled &&
        !string.IsNullOrWhiteSpace(AppleIssuerId) &&
        !string.IsNullOrWhiteSpace(AppleKeyId) &&
        !string.IsNullOrWhiteSpace(ApplePrivateKey) &&
        AppleBundleId == "com.loyalanimal.mobile";

    public bool GoogleConfigured =>
        GoogleEnabled &&
        GooglePackageName == "com.loyalanimal.mobile" &&
        !string.IsNullOrWhiteSpace(GoogleServiceAccountEmail) &&
        !string.IsNullOrWhiteSpace(GooglePrivateKey);
}
