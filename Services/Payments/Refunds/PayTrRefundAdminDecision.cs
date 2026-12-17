namespace LoyalAnimal.Server.Services.Payments.Refunds;

public sealed record PayTrRefundAdminDecision(
    bool? Approve,
    string? Reason,
    Dictionary<int, SellerBalanceInput>? RemainingByShop = null);

public sealed record SellerBalanceInput(long GrossMinor, long? CommissionMinor, long WithholdingMinor);

public static class PayTrRefundAdminDecisionRules
{
    public static bool IsValid(
        PayTrRefundAdminDecision? request)
    {
        return request != null
            && request.Approve.HasValue
            && (request.RemainingByShop == null || (request.Approve == true &&
                request.RemainingByShop.Count is > 0 and <= 100))
            && !string.IsNullOrWhiteSpace(request.Reason)
            && request.Reason.Length <= 500
            && !request.Reason.Any(char.IsControl);
    }
}
