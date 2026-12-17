using System.Data;
using LoyalAnimal.Server.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace LoyalAnimal.Server.Services.Payments.Refunds;

public sealed class PayTrRefundSettlementService
{
    private readonly AppDbContext _db;

    public PayTrRefundSettlementService(AppDbContext db)
    {
        _db = db;
    }

    // Internal database staging operation.
    // Must only be called after independent provider verification.
    internal async Task<bool> StageVerifiedRefundAsync(
        long refundId,
        long confirmedAmountMinor,
        CancellationToken ct = default)
    {
        if (refundId <= 0
            || confirmedAmountMinor <= 0
            || _db.Database.CurrentTransaction == null
            || _db.Database.CurrentTransaction
                .GetDbTransaction().IsolationLevel
                != IsolationLevel.Serializable)
            return false;

        var refund = await _db.PaymentRefunds
            .SingleOrDefaultAsync(
                x => x.Id == refundId, ct);

        if (refund == null
            || !PayTrRefundIntegrityRules.HasValidTimestamps(refund)
            || !PayTrRefundReferenceRules.IsValid(refund.ReferenceNo))
            return false;

        var payment = await _db.PaymentTransactions
            .SingleOrDefaultAsync(
                x => x.Id == refund.PaymentId, ct);

        if (payment == null)
            return false;

        var balance =
            await new PayTrRefundBalanceService(_db)
                .GetAsync(payment.Id, ct);

        if (!PayTrRefundCompletionRules.CanApply(
            payment,
            refund,
            confirmedAmountMinor,
            balance.RefundedMinor))
            return false;

        if (balance.ReservedMinor < refund.AmountMinor
            || balance.ReservedMinor >
                payment.AmountMinor - balance.RefundedMinor)
            return false;

        var totalRefunded = checked(
            balance.RefundedMinor + refund.AmountMinor);

        var nextStatus =
            PayTrRefundPaymentStatus.Calculate(
                payment.AmountMinor,
                totalRefunded);

        var now = DateTime.UtcNow;

        refund.Status = "Succeeded";
        refund.CompletedAtUtc = now;

        payment.Status = nextStatus;

        if (nextStatus == "Refunded")
            payment.RefundedAtUtc = now;

        return true;
    }
}
