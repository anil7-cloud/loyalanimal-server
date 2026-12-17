namespace LoyalAnimal.Server.Services.Payments.Refunds;

public sealed class PayTrRefundOptions
{
    public bool Enabled =>
        string.Equals(
            Environment.GetEnvironmentVariable(
                "PAYTR_REFUND_ENABLED"),
            "true",
            StringComparison.OrdinalIgnoreCase);

    public bool CanSendProviderRequests => false;
}
