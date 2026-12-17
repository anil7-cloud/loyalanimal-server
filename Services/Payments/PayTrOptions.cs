namespace LoyalAnimal.Server.Services.Payments;

public sealed class PayTrOptions
{
    public bool RefundSandbox { get; }

    public PayTrOptions(IHostEnvironment? environment = null)
    {
        RefundSandbox = TestMode && environment?.IsDevelopment() == true
            && Environment.GetEnvironmentVariable("PAYTR_REFUND_SANDBOX") == "true";
    }

    public bool Enabled { get; } =
        string.Equals(
            Environment.GetEnvironmentVariable("PAYTR_ENABLED"),
            "true",
            StringComparison.OrdinalIgnoreCase);

    public bool TestMode { get; } =
        !string.Equals(
            Environment.GetEnvironmentVariable("PAYTR_TEST_MODE"),
            "false",
            StringComparison.OrdinalIgnoreCase);

    public string MerchantId { get; } =
        Environment.GetEnvironmentVariable(
            "PAYTR_MERCHANT_ID") ?? "";

    public string MerchantKey { get; } =
        Environment.GetEnvironmentVariable(
            "PAYTR_MERCHANT_KEY") ?? "";

    public string MerchantSalt { get; } =
        Environment.GetEnvironmentVariable(
            "PAYTR_MERCHANT_SALT") ?? "";

    public bool IsConfigured =>
        Enabled &&
        !string.IsNullOrWhiteSpace(MerchantId) &&
        !string.IsNullOrWhiteSpace(MerchantKey) &&
        !string.IsNullOrWhiteSpace(MerchantSalt);

    public static readonly Uri TokenEndpoint =
        new("https://www.paytr.com/odeme/api/get-token");

    public static readonly TimeSpan RequestTimeout =
        TimeSpan.FromSeconds(30);
}
