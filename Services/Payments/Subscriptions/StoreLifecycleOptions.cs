namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public sealed class StoreLifecycleOptions
{
    public bool Enabled =>
        string.Equals(
            Environment.GetEnvironmentVariable(
                "STORE_LIFECYCLE_ENABLED"),
            "true",
            StringComparison.OrdinalIgnoreCase);

    public TimeSpan RefreshInterval =>
        TimeSpan.FromHours(6);

    public int BatchSize => 100;

    public byte[]? ReadEncryptionKey()
    {
        var value =
            Environment.GetEnvironmentVariable(
                "STORE_REFERENCE_ENCRYPTION_KEY");

        if (string.IsNullOrWhiteSpace(value))
            return null;

        try
        {
            var key = Convert.FromBase64String(value);

            if (key.Length == 32)
                return key;

            System.Security.Cryptography
                .CryptographicOperations.ZeroMemory(key);

            return null;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
