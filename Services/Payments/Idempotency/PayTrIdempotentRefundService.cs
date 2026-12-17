using System.Data;
using LoyalAnimal.Server.Data;
using LoyalAnimal.Server.Models;
using LoyalAnimal.Server.Services.Payments.Refunds;
using Microsoft.EntityFrameworkCore;

namespace LoyalAnimal.Server.Services.Payments.Idempotency;

public sealed class PayTrIdempotentRefundService
{
    private readonly AppDbContext _db;
    private readonly PayTrRefundOptions _options;

    public PayTrIdempotentRefundService(
        AppDbContext db,
        PayTrRefundOptions options)
    {
        _db = db;
        _options = options;
    }

    internal async Task<PayTrIdempotentRefundResult> ReserveAsync(
        int userId,
        long paymentId,
        long amountMinor,
        string reason,
        string key,
        CancellationToken ct = default)
    {
        var rejected = new PayTrIdempotentRefundResult(
            PayTrIdempotentRefundStatus.Rejected, null);

        if (!_options.Enabled ||
            userId <= 0 ||
            !PayTrRefundInputRules.IsValid(
                paymentId, amountMinor, reason) ||
            !PayTrRefundIdempotencyRules.IsValid(key))
            return rejected;

        var reference =
            PayTrStableRefundReference.Create(userId, key);

        await using var tx =
            await _db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, ct);

        var payment = await _db.PaymentTransactions
            .AsNoTracking()
            .SingleOrDefaultAsync(x =>
                x.Id == paymentId &&
                x.BuyerUserId == userId &&
                !x.IsTestMode &&
                x.Provider == "PayTR" &&
                x.Currency == "TRY", ct);

        if (payment == null)
            return rejected;

        var existing = await _db.PaymentRefunds
            .AsNoTracking()
            .SingleOrDefaultAsync(x =>
                x.ReferenceNo == reference, ct);

        if (existing != null)
        {
            if (!PayTrRefundReplayRules.Matches(
                existing, userId, paymentId,
                amountMinor, reason, reference))
                return new(
                    PayTrIdempotentRefundStatus.Conflict, null);

            return new(
                PayTrIdempotentRefundStatus.Existing,
                existing.Id);
        }

        // REFUND TRANSFER GUARD
        if (!await LoyalAnimal.Server.Services.Payments.Transfers
            .PayTrRefundTransferGuard.CanReserveRefundAsync(
                _db, paymentId, false, ct))
            return rejected;

        var balance =
            await new PayTrRefundBalanceService(_db)
                .GetAsync(paymentId, ct);

        if (!PayTrRefundRules.CanReserve(
            payment, amountMinor,
            balance.RefundedMinor,
            balance.ReservedMinor))
            return rejected;

        var refund = new PaymentRefund
        {
            PaymentId = paymentId,
            RequestedByUserId = userId,
            AmountMinor = amountMinor,
            Currency = "TRY",
            ReferenceNo = reference,
            Status = "Requested",
            Reason = reason.Trim(),
            IsTestMode = false,
            CreatedAtUtc = DateTime.UtcNow
        };

        if (!PayTrRefundReferenceRules.IsValid(reference) ||
            !PayTrRefundIntegrityRules.HasValidTimestamps(refund))
            return rejected;

        _db.PaymentRefunds.Add(refund);

        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return new(
            PayTrIdempotentRefundStatus.Created,
            refund.Id);
    }
}
