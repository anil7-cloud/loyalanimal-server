namespace LoyalAnimal.Server.Services.Payments.Transfers;

public sealed record PayTrTransferIdentity(
    int ShopId,
    long PaymentId,
    long AmountMinor,
    string OperationKey);
