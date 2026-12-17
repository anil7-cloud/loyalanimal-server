using LoyalAnimal.Server.Data;
using Microsoft.EntityFrameworkCore;

namespace LoyalAnimal.Server.Services.Payments.Transfers;

internal static class PayTrRefundTransferGuard
{
    internal static async Task<bool> CanReserveRefundAsync(
        AppDbContext db,
        long paymentId,
        bool testMode,
        CancellationToken ct)
    {
        if (paymentId <= 0 ||
            db.Database.CurrentTransaction == null)
            return false;

        return !await db.PayTrSellerTransfers.AnyAsync(x =>
            x.PaymentId == paymentId &&
            x.IsTestMode == testMode &&
            x.Status != PayTrTransferStatus.Cancelled &&
            x.Status != PayTrTransferStatus.Failed, ct);
    }

    internal static async Task<bool> CanReserveTransferAsync(
        AppDbContext db,
        long paymentId,
        CancellationToken ct)
    {
        if (paymentId <= 0 ||
            db.Database.CurrentTransaction == null)
            return false;

        return !await db.PaymentRefunds.AnyAsync(x =>
            x.PaymentId == paymentId &&
            x.Status != "Rejected" &&
            x.Status != "Failed", ct);
    }
}
