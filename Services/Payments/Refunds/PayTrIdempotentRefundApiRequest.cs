namespace LoyalAnimal.Server.Services.Payments.Refunds;

public sealed record PayTrIdempotentRefundApiRequest(
    long AmountMinor,
    string? Reason,
    string? IdempotencyKey);
