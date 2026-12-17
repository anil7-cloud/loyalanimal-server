namespace LoyalAnimal.Server.Services.Payments.Transfers;

public static class PayTrTransferTimestampRules
{
    public static bool IsValid(
        PayTrTransferStatus status,
        DateTime created,
        DateTime? approved,
        DateTime? started,
        DateTime? completed)
    {
        if (created == default ||
            created.Kind != DateTimeKind.Utc)
            return false;

        foreach (var time in new[] { approved, started, completed })
        {
            if (time.HasValue &&
                (time.Value.Kind != DateTimeKind.Utc ||
                 time.Value < created))
                return false;
        }

        if (started.HasValue &&
            (!approved.HasValue || started.Value < approved.Value))
            return false;

        if (completed.HasValue &&
            ((started.HasValue && completed.Value < started.Value) ||
             (approved.HasValue && completed.Value < approved.Value)))
            return false;

        return status switch
        {
            PayTrTransferStatus.Reserved =>
                approved == null && started == null && completed == null,

            PayTrTransferStatus.Approved =>
                approved != null && started == null && completed == null,

            PayTrTransferStatus.Processing or
            PayTrTransferStatus.Unknown =>
                approved != null && started != null && completed == null,

            PayTrTransferStatus.Succeeded or
            PayTrTransferStatus.Failed =>
                approved != null && started != null && completed != null,

            PayTrTransferStatus.Cancelled =>
                started == null && completed != null,

            _ => false
        };
    }
}
