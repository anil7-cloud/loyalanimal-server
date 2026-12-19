namespace LoyalAnimal.Server.Services.Payments.Shopier;

public sealed class ShopierOptions
{
    private static string Read(string key) =>
        Environment.GetEnvironmentVariable(key)?.Trim() ?? "";

    public bool Enabled =>
        string.Equals(
            Read("SHOPIER_ENABLED"),
            "true",
            StringComparison.OrdinalIgnoreCase);

    public string AccessToken =>
        Read("SHOPIER_ACCESS_TOKEN");

    public string ApiBaseUrl =>
        "https://api.shopier.com/v1/";

    public bool IsConfigured =>
        Enabled &&
        !string.IsNullOrWhiteSpace(AccessToken);

    public TimeSpan Timeout =>
        TimeSpan.FromSeconds(30);
}
