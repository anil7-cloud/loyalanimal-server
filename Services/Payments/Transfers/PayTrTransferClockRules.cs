using LoyalAnimal.Server.Models;

namespace LoyalAnimal.Server.Services.Payments.Transfers;

public static class PayTrTransferClockRules
{
    public static bool IsValid(
        PayTrSellerTransferRecord? record,
        DateTime now)
    {
        if (now == default ||
            now.Kind != DateTimeKind.Utc ||
            !PayTrTransferRecordRules.IsValid(record))
            return false;

        return record!.CreatedAtUtc <= now
            && (!record.ApprovedAtUtc.HasValue ||
                record.ApprovedAtUtc.Value <= now)
            && (!record.StartedAtUtc.HasValue ||
                record.StartedAtUtc.Value <= now)
            && (!record.CompletedAtUtc.HasValue ||
                record.CompletedAtUtc.Value <= now);
    }
}
