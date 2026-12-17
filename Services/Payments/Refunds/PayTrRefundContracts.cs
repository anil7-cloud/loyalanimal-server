namespace LoyalAnimal.Server.Services.Payments.Refunds;

public sealed record PayTrRefundCreateRequest(
    long AmountMinor,
    string? Reason);

public sealed record PayTrRefundDecisionRequest(
    bool Approve);

public sealed record PayTrRefundPublicResponse(
    long Id,
    long PaymentId,
    long AmountMinor,
    string Currency,
    string Status,
    DateTime CreatedAtUtc,
    DateTime? CompletedAtUtc);
