namespace LoyalAnimal.Server.Services.Payments.Transfers;

public sealed record PayTrTransferReservationResult(
    PayTrTransferReservationStatus Status,
    long? TransferId = null);
