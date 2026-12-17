namespace LoyalAnimal.Server.Services.Payments.Transfers;

public static class PayTrTransferTransitionRules
{
    public static bool CanTransition(
        PayTrTransferStatus current,
        PayTrTransferStatus next)
    {
        return (current, next) switch
        {
            (PayTrTransferStatus.Reserved,
             PayTrTransferStatus.Approved) => true,

            (PayTrTransferStatus.Reserved,
             PayTrTransferStatus.Cancelled) => true,

            (PayTrTransferStatus.Approved,
             PayTrTransferStatus.Processing) => true,

            (PayTrTransferStatus.Approved,
             PayTrTransferStatus.Cancelled) => true,

            (PayTrTransferStatus.Processing,
             PayTrTransferStatus.Unknown) => true,

            (PayTrTransferStatus.Processing,
             PayTrTransferStatus.Succeeded) => true,

            (PayTrTransferStatus.Processing,
             PayTrTransferStatus.Failed) => true,

            (PayTrTransferStatus.Unknown,
             PayTrTransferStatus.Succeeded) => true,

            (PayTrTransferStatus.Unknown,
             PayTrTransferStatus.Failed) => true,

            _ => false
        };
    }

    public static bool HoldsReservation(
        PayTrTransferStatus status)
    {
        return status is
            PayTrTransferStatus.Reserved or
            PayTrTransferStatus.Approved or
            PayTrTransferStatus.Processing or
            PayTrTransferStatus.Unknown;
    }
}
