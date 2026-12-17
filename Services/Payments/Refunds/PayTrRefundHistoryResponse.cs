namespace LoyalAnimal.Server.Services.Payments.Refunds;

public sealed record PayTrRefundHistoryResponse(
    int Page,
    int PageSize,
    IReadOnlyList<PayTrRefundPublicResponse> Items,
    long? AvailableMinor = null);
