using LoyalAnimal.Server.Models;

namespace LoyalAnimal.Server.Services.Payments.Transfers;

internal static class PayTrTransferReservationPreflight
{
    internal static PayTrTransferReservationResult Check(
        PayTrTransferOptions options,
        PayTrTransferIdentity identity,
        PayTrSellerTransferRecord? existing,
        bool testMode)
    {
        if (!options.Enabled)
            return new(PayTrTransferReservationStatus.Disabled);

        if (!PayTrTransferIdentityRules.IsValid(identity))
            return new(PayTrTransferReservationStatus.Rejected);

        if (existing != null)
        {
            return PayTrTransferRecordReplayRules.Matches(
                existing, identity, testMode)
                && existing.Id > 0
                ? new(PayTrTransferReservationStatus.Existing, existing.Id)
                : new(PayTrTransferReservationStatus.Conflict);
        }

        // No database reservation has been performed.
        return new(PayTrTransferReservationStatus.Rejected);
    }
}
