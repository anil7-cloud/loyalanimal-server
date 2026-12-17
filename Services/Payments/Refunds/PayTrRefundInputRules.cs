namespace LoyalAnimal.Server.Services.Payments.Refunds;

public static class PayTrRefundInputRules
{
    public static bool IsValid(
        long paymentId,
        long amountMinor,
        string? reason)
    {
        return paymentId > 0
            && amountMinor > 0
            && reason != null
            && reason.Length <= 500
            && !string.IsNullOrWhiteSpace(reason)
            && !reason.Any(char.IsControl);
    }

    public static bool IsValidPage(int page)
        => page >= 1 && page <= 1000;

    public static bool IsValidRefundId(long refundId)
        => refundId > 0;
}
