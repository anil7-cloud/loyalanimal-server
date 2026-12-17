namespace LoyalAnimal.Server.Services.Payments.Refunds;

public sealed record PayTrRefundRequestIdentity(
    int UserId,
    long PaymentId,
    long AmountMinor,
    string Reason,
    string IdempotencyKey)
{
    public bool IsValid()
        => UserId > 0
            && PayTrRefundInputRules.IsValid(
                PaymentId, AmountMinor, Reason)
            && PayTrRefundIdempotencyRules.IsValid(
                IdempotencyKey);
}
