using LoyalAnimal.Server.Data;
using LoyalAnimal.Server.Models;
using Microsoft.EntityFrameworkCore;

namespace LoyalAnimal.Server.Services.Payments;

public sealed class PayTrPaymentRecoveryService
{
    private readonly AppDbContext _db;
    private readonly PayTrOptions _options;

    public PayTrPaymentRecoveryService(
        AppDbContext db,
        PayTrOptions options)
    {
        _db = db;
        _options = options;
    }

    public async Task<PaymentTransaction?> FindAsync(
        int userId,
        long orderId,
        CancellationToken ct = default)
    {
        if (userId <= 0
            || orderId <= 0
            || !_options.IsConfigured
            || !_options.TestMode)
            return null;

        var latest = await _db.PaymentTransactions
            .AsNoTracking()
            .Where(x =>
                x.BuyerUserId == userId
                && x.ReferenceId == orderId
                && x.Purpose == "PetShopOrder"
                && x.Provider == "PayTR"
                && x.Currency == "TRY"
                && x.AmountMinor > 0
                && x.IsTestMode)
            .OrderByDescending(x => x.Id)
            .FirstOrDefaultAsync(ct);

        if (latest != null) await ApplyReviewStatusAsync(latest, ct);
        return latest;
    }

    // Only apply to detached response data. A signed callback still needs the stored Pending state.
    internal async Task ApplyReviewStatusAsync(PaymentTransaction latest, CancellationToken ct)
    {
        if (!latest.IsTestMode || latest.Purpose != PaymentPurpose.PetShopOrder) return;
        var orderId = latest.ReferenceId;
        // Do not offer checkout or a retry while an older receipt is disputed.
        if (latest.Status is "Pending" or "Failed" &&
            await _db.PaymentTransactions.AsNoTracking().AnyAsync(x =>
                x.Id < latest.Id && x.IsTestMode && x.Purpose == latest.Purpose &&
                x.ReferenceId == orderId && x.Status == "Failed" &&
                (x.ReceivedAmountMinor == null || x.ReceivedAmountMinor != 0), ct))
            latest.Status = "ReviewRequired";
        if (latest.Status == "Pending" &&
            (latest.CheckoutStatus is "Unknown" or "Failed" ||
             (latest.CheckoutStatus == "Processing" && latest.CheckoutStartedAtUtc < DateTime.UtcNow - PayTrOptions.RequestTimeout)))
            latest.Status = "ReviewRequired";
    }
}
