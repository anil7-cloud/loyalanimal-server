using System.Data;
using LoyalAnimal.Server.Data;
using LoyalAnimal.Server.Models;
using Microsoft.EntityFrameworkCore;

namespace LoyalAnimal.Server.Services.Payments.Refunds;

public sealed class PayTrRefundReservationService
{
    private readonly AppDbContext _db;
    private readonly PayTrRefundOptions _options;

    public PayTrRefundReservationService(
        AppDbContext db,
        PayTrRefundOptions options)
    {
        _db = db;
        _options = options;
    }

    internal async Task<long?> ReserveAsync(
        int userId,
        long paymentId,
        long amountMinor,
        string reason,
        CancellationToken ct = default)
    {
        if (!_options.Enabled
            || userId <= 0
            || !PayTrRefundInputRules.IsValid(
                paymentId, amountMinor, reason))
            return null;

        await using var tx =
            await _db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, ct);

        var payment = await _db.PaymentTransactions
            .AsNoTracking()
            .SingleOrDefaultAsync(x =>
                x.Id == paymentId
                && x.BuyerUserId == userId, ct);

        if (payment == null)
            return null;

        // REFUND TRANSFER GUARD
        if (!await LoyalAnimal.Server.Services.Payments.Transfers
            .PayTrRefundTransferGuard.CanReserveRefundAsync(
                _db, paymentId, false, ct))
            return null;

        var balance =
            await new PayTrRefundBalanceService(_db)
                .GetAsync(paymentId, ct);

        if (!PayTrRefundRules.CanReserve(
            payment,
            amountMinor,
            balance.RefundedMinor,
            balance.ReservedMinor))
            return null;

        if (!LoyalAnimal.Server.Services.Payments.Finance.PayTrRefundFinancialRules
            .TryRemaining(payment.AmountMinor, balance.RefundedMinor,
                amountMinor, out var remainingAfterRefund)
            || balance.ReservedMinor < 0
            || balance.ReservedMinor > remainingAfterRefund)
            return null;

        var refund = new PaymentRefund
        {
            PaymentId = paymentId,
            RequestedByUserId = userId,
            AmountMinor = amountMinor,
            Currency = "TRY",
            ReferenceNo =
                PayTrRefundRules.CreateReference(),
            Status = "Requested",
            Reason = reason.Trim(),
            IsTestMode = false,
            CreatedAtUtc = DateTime.UtcNow
        };

        if (!PayTrRefundReferenceRules.IsValid(
                refund.ReferenceNo)
            || !PayTrRefundIntegrityRules.HasValidTimestamps(refund))
            return null;

        _db.PaymentRefunds.Add(refund);

        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return refund.Id;
    }
}
