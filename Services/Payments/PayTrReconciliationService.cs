using System.Data;
using Microsoft.EntityFrameworkCore;
using LoyalAnimal.Server.Data;
using LoyalAnimal.Server.Models;

namespace LoyalAnimal.Server.Services.Payments;

public sealed class PayTrReconciliationService
{
    private readonly AppDbContext _db;
    private readonly PayTrStatusClient _status;
    private readonly PayTrSettlementService _settlement;
    private readonly PayTrOptions _options;

    public PayTrReconciliationService(
        AppDbContext db,
        PayTrStatusClient status,
        PayTrSettlementService settlement,
        PayTrOptions options)
    {
        _db = db;
        _status = status;
        _settlement = settlement;
        _options = options;
    }

    internal async Task<bool> ReconcileAsync(
        long paymentId,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        if (paymentId <= 0 ||
            !_options.IsConfigured ||
            _options.TestMode)
            return false;

        // Live settlement remains explicitly disabled.
        if (Environment.GetEnvironmentVariable(
                "PAYTR_SETTLEMENT_ENABLED") != "true")
            return false;

        var snapshot = await _db.PaymentTransactions
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == paymentId, ct);

        if (snapshot is null ||
            snapshot.IsTestMode ||
            snapshot.Status !=
                PaymentTransactionStatus.ReviewRequired)
            return false;

        // External network request occurs outside
        // the database transaction.
        var verified = await _status.QueryAsync(
            snapshot, ct);

        if (verified is null ||
            verified.IsTestMode ||
            verified.MerchantOid != snapshot.MerchantOid ||
            verified.AmountMinor != snapshot.AmountMinor ||
            verified.TotalMinor != snapshot.AmountMinor)
            return false;

        await using var tx =
            await _db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, ct);

        var payment = await _db.PaymentTransactions
            .SingleOrDefaultAsync(
                x => x.Id == paymentId, ct);

        if (payment is null)
            return false;

        await _db.Entry(payment).ReloadAsync(ct);

        if (_db.Entry(payment).State ==
            EntityState.Detached)
            return false;

        if (payment.MerchantOid != snapshot.MerchantOid ||
            payment.BuyerUserId != snapshot.BuyerUserId ||
            payment.Purpose != snapshot.Purpose ||
            payment.ReferenceId != snapshot.ReferenceId ||
            payment.AmountMinor != snapshot.AmountMinor)
            return false;

        if (!PayTrSettlementGuard.CanSettle(
                payment,
                verified.AmountMinor,
                true,
                verified.IsTestMode))
            return false;

        if (!await _settlement.StageVerifiedPaymentAsync(
                payment,
                verified.AmountMinor,
                ct))
            return false;

        await _db.SaveChangesAsync(ct);

        await tx.CommitAsync(ct);

        return true;
    }
}
