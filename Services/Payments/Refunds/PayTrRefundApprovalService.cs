using LoyalAnimal.Server.Data;
using Microsoft.EntityFrameworkCore;

namespace LoyalAnimal.Server.Services.Payments.Refunds;

public sealed class PayTrRefundApprovalService
{
    private readonly AppDbContext _db;
    private readonly PayTrRefundOptions _options;

    public PayTrRefundApprovalService(
        AppDbContext db,
        PayTrRefundOptions options)
    {
        _db = db;
        _options = options;
    }

    // Internal operation only.
    // Administrator authorization is required
    // before exposing this through any API.
    internal async Task<bool> DecideAsync(
        long refundId,
        bool approve,
        CancellationToken ct = default)
    {
        if (!_options.Enabled || refundId <= 0)
            return false;

        var next = approve
            ? "Approved"
            : "Rejected";

        DateTime? completed = approve
            ? null
            : DateTime.UtcNow;

        var affected = await _db.PaymentRefunds
            .Where(x =>
                x.Id == refundId
                && x.Status == "Requested"
                && !x.IsTestMode
                && x.Currency == "TRY"
                && x.AmountMinor > 0
                && x.StartedAtUtc == null
                && x.CompletedAtUtc == null)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.Status, next)
                .SetProperty(x => x.CompletedAtUtc, completed),
                ct);

        return affected == 1;
    }
}
