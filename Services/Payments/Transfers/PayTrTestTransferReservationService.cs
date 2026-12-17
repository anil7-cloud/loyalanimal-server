using System.Data;
using LoyalAnimal.Server.Data;
using Microsoft.EntityFrameworkCore;

namespace LoyalAnimal.Server.Services.Payments.Transfers;

internal sealed class PayTrTestTransferReservationService(
    AppDbContext db)
{
    internal async Task<PayTrTransferReservationResult> ReserveAsync(
        int adminId,
        PayTrTransferIdentity identity,
        CancellationToken ct = default)
    {
        var rejected = new PayTrTransferReservationResult(
            PayTrTransferReservationStatus.Rejected);

        if (adminId <= 0 ||
            !PayTrTransferIdentityRules.IsValid(identity))
            return rejected;

        // Test reservation only. No external payment request.
        await using var tx =
            await db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, ct);

        if (!await db.Users.AnyAsync(x =>
            x.Id == adminId && x.IsAdmin, ct))
            return rejected;

        var payment = await db.PaymentTransactions
            .AsNoTracking()
            .SingleOrDefaultAsync(x =>
                x.Id == identity.PaymentId &&
                x.IsTestMode, ct);

        if (payment == null ||
            payment.BuyerUserId == adminId)
            return rejected;

        var shop = await db.Shops.AsNoTracking()
            .SingleOrDefaultAsync(x =>
                x.Id == identity.ShopId &&
                x.IsApproved &&
                x.IsActive, ct);

        if (shop == null || shop.OwnerUserId == adminId)
            return rejected;

        var existing = await db.PayTrSellerTransfers
            .AsNoTracking()
            .SingleOrDefaultAsync(x =>
                x.ShopId == identity.ShopId &&
                x.OperationKey == identity.OperationKey &&
                x.IsTestMode, ct);

        if (existing != null)
        {
            return PayTrTransferRecordReplayRules.Matches(
                existing, identity, true) && existing.Id > 0
                ? new(PayTrTransferReservationStatus.Existing,
                    existing.Id)
                : new(PayTrTransferReservationStatus.Conflict);
        }

        if (!PayTrTransferPaymentRules.IsEligible(
            payment, identity, true))
            return rejected;

        if (!await PayTrRefundTransferGuard
            .CanReserveTransferAsync(
                db, identity.PaymentId, ct))
            return rejected;

        var earned = await new PayTrTestSellerEntitlementService(db)
            .GetAsync(identity.ShopId, identity.PaymentId, ct);

        if (!earned.HasValue)
            return rejected;

        var records = await db.PayTrSellerTransfers
            .AsNoTracking()
            .Where(x =>
                x.PaymentId == identity.PaymentId &&
                x.ShopId == identity.ShopId &&
                x.IsTestMode)
            .ToListAsync(ct);

        var now = DateTime.UtcNow;

        if (records.Any(x =>
            !PayTrTransferClockRules.IsValid(x, now)))
            return rejected;

        var balance = PayTrTransferBalanceCalculator.Calculate(
            earned.Value,
            identity.ShopId,
            identity.PaymentId,
            true,
            records);

        if (balance == null)
            return rejected;

        var record = PayTrTransferRecordFactory.Create(
            identity, balance, true, now);

        if (record == null)
            return rejected;

        db.PayTrSellerTransfers.Add(record);

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return new(
            PayTrTransferReservationStatus.Created,
            record.Id);
    }
}
