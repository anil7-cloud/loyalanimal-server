namespace LoyalAnimal.Server.Services.Payments.Transfers;

public static class PayTrTransferReservationResultRules
{
    public static bool IsValid(
        PayTrTransferReservationResult? result)
    {
        if (result == null)
            return false;

        return result.Status switch
        {
            PayTrTransferReservationStatus.Created or
            PayTrTransferReservationStatus.Existing =>
                result.TransferId is > 0,

            PayTrTransferReservationStatus.Disabled or
            PayTrTransferReservationStatus.Rejected or
            PayTrTransferReservationStatus.Conflict =>
                result.TransferId == null,

            _ => false
        };
    }
}
