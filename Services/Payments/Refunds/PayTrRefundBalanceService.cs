using LoyalAnimal.Server.Data;
using Microsoft.EntityFrameworkCore;

namespace LoyalAnimal.Server.Services.Payments.Refunds;

public sealed record PayTrRefundBalance(
    long RefundedMinor,
    long ReservedMinor)
{
    public long RemainingForTest(LoyalAnimal.Server.Models.PaymentTransaction payment)
    {
        if (!payment.IsTestMode || payment.PaidAtUtc == null || payment.RefundedAtUtc != null ||
            payment.ReceivedAmountMinor != payment.AmountMinor || RefundedMinor < 0 ||
            payment.AmountMinor <= RefundedMinor || ReservedMinor < 0 ||
            payment.Status != (RefundedMinor == 0 ? "Paid" : "PartiallyRefunded"))
            return 0;
        return payment.AmountMinor - RefundedMinor;
    }
}

public sealed class PayTrRefundBalanceService
{
    private readonly AppDbContext _db;

    public PayTrRefundBalanceService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<PayTrRefundBalance> GetAsync(
        long paymentId,
        CancellationToken ct = default, bool testMode = false)
    {
        if (paymentId <= 0)
            throw new ArgumentOutOfRangeException(
                nameof(paymentId));

        var rows = await _db.PaymentRefunds
            .AsNoTracking()
            .Where(x => x.PaymentId == paymentId)
            .Select(x => new
            {
                x.AmountMinor,
                x.Status,
                x.Currency,
                x.IsTestMode
            })
            .ToListAsync(ct);

        long refunded = 0;
        long reserved = 0;

        foreach (var row in rows)
        {
            if (row.AmountMinor <= 0
                || row.Currency != "TRY"
                || row.IsTestMode != testMode)
                throw new InvalidOperationException(
                    "Invalid refund record.");

            checked
            {
                switch (row.Status)
                {
                    case "Succeeded":
                        refunded += row.AmountMinor;
                        break;

                    case "Requested":
                    case "Approved":
                    case "Processing":
                    case "Unknown":
                        reserved += row.AmountMinor;
                        break;

                    case "Rejected":
                    case "Failed":
                        break;

                    default:
                        throw new InvalidOperationException(
                            "Unknown refund state.");
                }
            }
        }

        return new PayTrRefundBalance(
            refunded, reserved);
    }
}
