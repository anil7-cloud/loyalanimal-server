namespace LoyalAnimal.Server.Services.Payments.Refunds;

public static class PayTrIdempotentRefundApiRules
{
    public static bool IsValid(
        int userId,
        long paymentId,
        PayTrIdempotentRefundApiRequest? request)
    {
        if (userId <= 0 ||
            paymentId <= 0 ||
            request == null ||
            request.AmountMinor <= 0)
            return false;

        var reason = request.Reason;

        if (string.IsNullOrWhiteSpace(reason) ||
            reason.Length > 500 ||
            reason.Any(char.IsControl))
            return false;

        return Guid.TryParseExact(
                request.IdempotencyKey,
                "D",
                out var key)
            && key != Guid.Empty
            && key.ToString("D") == request.IdempotencyKey;
    }
}
