namespace LoyalAnimal.Server.Services.Payments.Idempotency;

public enum PayTrIdempotentRefundStatus
{
    Rejected = 0,
    Created = 1,
    Existing = 2,
    Conflict = 3
}

public sealed record PayTrIdempotentRefundResult(
    PayTrIdempotentRefundStatus Status,
    long? RefundId);
