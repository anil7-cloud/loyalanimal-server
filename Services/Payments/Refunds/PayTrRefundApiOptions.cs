namespace LoyalAnimal.Server.Services.Payments.Refunds;

public sealed class PayTrRefundApiOptions
{
    public bool ReadEnabled =>
        string.Equals(
            Environment.GetEnvironmentVariable(
                "PAYTR_REFUND_READ_ENABLED"),
            "true",
            StringComparison.OrdinalIgnoreCase);

    public bool WriteEnabled => false;

    public bool AdminDecisionEnabled => false;
}
