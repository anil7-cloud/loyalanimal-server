using LoyalAnimal.Server.Data;
using Microsoft.EntityFrameworkCore;

namespace LoyalAnimal.Server.Services.Payments.Refunds;

public sealed class PayTrRefundUncertaintyService
{
    private readonly AppDbContext _db;

    public PayTrRefundUncertaintyService(AppDbContext db)
    {
        _db = db;
    }

    internal async Task<bool> MarkUnknownAsync(
        long refundId,
        CancellationToken ct = default)
    {
        if (refundId <= 0)
            return false;

        var affected = await _db.PaymentRefunds
            .Where(x =>
                x.Id == refundId
                && x.Status == "Processing"
                && !x.IsTestMode
                && x.StartedAtUtc != null
                && x.CompletedAtUtc == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Status, "Unknown"),
                ct);

        return affected == 1;
    }
}
