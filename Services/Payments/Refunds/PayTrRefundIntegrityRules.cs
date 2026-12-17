using LoyalAnimal.Server.Models;

namespace LoyalAnimal.Server.Services.Payments.Refunds;

public static class PayTrRefundIntegrityRules
{
    public static bool HasValidTimestamps(PaymentRefund r)
    {
        if (r.CreatedAtUtc == default)
            return false;

        if (r.StartedAtUtc.HasValue
            && r.StartedAtUtc.Value < r.CreatedAtUtc)
            return false;

        if (r.CompletedAtUtc.HasValue
            && r.CompletedAtUtc.Value < r.CreatedAtUtc)
            return false;

        if (r.StartedAtUtc.HasValue
            && r.CompletedAtUtc.HasValue
            && r.CompletedAtUtc.Value < r.StartedAtUtc.Value)
            return false;

        return r.Status switch
        {
            "Requested" or "Approved" =>
                r.StartedAtUtc == null
                && r.CompletedAtUtc == null,

            "Processing" or "Unknown" =>
                r.StartedAtUtc != null
                && r.CompletedAtUtc == null,

            "Succeeded" or "Failed" =>
                r.StartedAtUtc != null
                && r.CompletedAtUtc != null,

            "Rejected" =>
                r.StartedAtUtc == null
                && r.CompletedAtUtc != null,

            _ => false
        };
    }
}
