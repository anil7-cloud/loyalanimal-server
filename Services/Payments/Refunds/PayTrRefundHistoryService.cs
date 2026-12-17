using LoyalAnimal.Server.Data;
using Microsoft.EntityFrameworkCore;

namespace LoyalAnimal.Server.Services.Payments.Refunds;

public sealed record PayTrRefundHistoryItem(
    long Id,
    long PaymentId,
    long AmountMinor,
    string Currency,
    string Status,
    DateTime CreatedAtUtc,
    DateTime? CompletedAtUtc);

public sealed class PayTrRefundHistoryService
{
    private readonly AppDbContext _db;

    public PayTrRefundHistoryService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<List<PayTrRefundHistoryItem>> GetAsync(
        int userId,
        long paymentId,
        int page = 1,
        CancellationToken ct = default)
    {
        if (userId <= 0
            || paymentId <= 0
            || !PayTrRefundInputRules.IsValidPage(page))
            return new();

        return await _db.PaymentRefunds
            .AsNoTracking()
            .Where(x =>
                x.PaymentId == paymentId
                && x.RequestedByUserId == userId
                && !x.IsTestMode
                && _db.PaymentTransactions.Any(p =>
                    p.Id == x.PaymentId
                    && p.BuyerUserId == userId
                    && !p.IsTestMode))
            .OrderByDescending(x => x.Id)
            .Skip((page - 1) * 50)
            .Take(50)
            .Select(x => new PayTrRefundHistoryItem(
                x.Id,
                x.PaymentId,
                x.AmountMinor,
                x.Currency,
                x.Status,
                x.CreatedAtUtc,
                x.CompletedAtUtc))
            .ToListAsync(ct);
    }
}
