using LoyalAnimal.Server.Data;
using Microsoft.EntityFrameworkCore;

namespace LoyalAnimal.Server.Services.Payments.Refunds;

public sealed class PayTrRefundReadService
{
    private readonly AppDbContext _db;

    public PayTrRefundReadService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<PayTrRefundHistoryResponse?> GetAsync(
        int userId,
        long paymentId,
        int page,
        CancellationToken ct = default, bool testMode = false)
    {
        if (userId <= 0
            || paymentId <= 0
            || !PayTrRefundInputRules.IsValidPage(page))
            return null;

        var payments = _db.PaymentTransactions
            .AsNoTracking()
            .Where(p =>
                p.Id == paymentId
                && p.BuyerUserId == userId
                && p.Provider == "PayTR"
                && p.Currency == "TRY"
                && p.IsTestMode == testMode);

        var payment = await payments.SingleOrDefaultAsync(ct);
        if (payment == null)
            return null;

        var items = await _db.PaymentRefunds
            .AsNoTracking()
            .Where(r =>
                r.PaymentId == paymentId
                && r.RequestedByUserId == userId
                && r.IsTestMode == testMode
                && r.Currency == "TRY"
                && payments.Any(p => p.Id == r.PaymentId))
            .OrderByDescending(r => r.Id)
            .Skip((page - 1) * 50)
            .Take(50)
            .Select(r => new PayTrRefundPublicResponse(
                r.Id,
                r.PaymentId,
                r.AmountMinor,
                r.Currency,
                r.Status,
                r.CreatedAtUtc,
                r.CompletedAtUtc))
            .ToListAsync(ct);

        long? available = null;
        if (testMode)
        {
            var balance = await new PayTrRefundBalanceService(_db).GetAsync(paymentId, ct, true);
            available = balance.ReservedMinor == 0 ? balance.RemainingForTest(payment) : 0;
        }
        return new PayTrRefundHistoryResponse(page, 50, items, available);
    }
}
