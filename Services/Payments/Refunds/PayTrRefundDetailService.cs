using LoyalAnimal.Server.Data;
using Microsoft.EntityFrameworkCore;

namespace LoyalAnimal.Server.Services.Payments.Refunds;

public sealed class PayTrRefundDetailService
{
    private readonly AppDbContext _db;

    public PayTrRefundDetailService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<PayTrRefundPublicResponse?> GetAsync(
        int userId,
        long refundId,
        CancellationToken ct = default, bool testMode = false)
    {
        if (userId <= 0 || refundId <= 0)
            return null;

        return await _db.PaymentRefunds
            .AsNoTracking()
            .Where(r =>
                r.Id == refundId
                && r.RequestedByUserId == userId
                && r.IsTestMode == testMode
                && r.Currency == "TRY"
                && _db.PaymentTransactions.Any(p =>
                    p.Id == r.PaymentId
                    && p.BuyerUserId == userId
                    && p.Provider == "PayTR"
                    && p.Currency == "TRY"
                    && p.IsTestMode == testMode))
            .Select(r => new PayTrRefundPublicResponse(
                r.Id,
                r.PaymentId,
                r.AmountMinor,
                r.Currency,
                r.Status,
                r.CreatedAtUtc,
                r.CompletedAtUtc))
            .SingleOrDefaultAsync(ct);
    }
}
