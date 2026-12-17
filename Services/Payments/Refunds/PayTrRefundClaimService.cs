using LoyalAnimal.Server.Data;
using Microsoft.EntityFrameworkCore;

namespace LoyalAnimal.Server.Services.Payments.Refunds;

public sealed class PayTrRefundClaimService
{
    private readonly AppDbContext _db;
    private readonly PayTrRefundOptions _options;

    public PayTrRefundClaimService(
        AppDbContext db,
        PayTrRefundOptions options)
    {
        _db = db;
        _options = options;
    }

    internal async Task<bool> ClaimAsync(
        long refundId,
        CancellationToken ct = default)
    {
        if (refundId <= 0
            || !_options.Enabled
            || !_options.CanSendProviderRequests)
            return false;

        var now = DateTime.UtcNow;

        var affected = await _db.PaymentRefunds
            .Where(x =>
                x.Id == refundId
                && x.Status == "Approved"
                && x.AmountMinor > 0
                && x.Currency == "TRY"
                && !x.IsTestMode
                && x.StartedAtUtc == null
                && x.CompletedAtUtc == null
                && _db.PaymentTransactions.Any(p =>
                    p.Id == x.PaymentId
                    && p.Provider == "PayTR"
                    && p.Currency == "TRY"
                    && !p.IsTestMode
                    && p.PaidAtUtc != null
                    && p.RefundedAtUtc == null
                    && p.BuyerUserId == x.RequestedByUserId
                    && p.AmountMinor >= x.AmountMinor
                    && p.ReceivedAmountMinor == p.AmountMinor
                    && (p.Status == "Paid"
                        || p.Status == "PartiallyRefunded")))
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Status, "Processing")
                .SetProperty(
                    x => x.StartedAtUtc,
                    (DateTime?)now),
                ct);

        return affected == 1;
    }
}
