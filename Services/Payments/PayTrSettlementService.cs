using Microsoft.EntityFrameworkCore;
using LoyalAnimal.Server.Data;
using LoyalAnimal.Server.Models;
using LoyalAnimal.Shared;

namespace LoyalAnimal.Server.Services.Payments;

public sealed class PayTrSettlementService
{
    private readonly AppDbContext _db;
    private readonly PayTrPaymentTargetService _targets;

    public PayTrSettlementService(
        AppDbContext db,
        PayTrPaymentTargetService targets)
    {
        _db = db;
        _targets = targets;
    }

    internal async Task<bool> StageVerifiedPaymentAsync(
        PaymentTransaction payment,
        long verifiedAmountMinor,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        if (_db.Database.CurrentTransaction is null)
            throw new InvalidOperationException(
                "Settlement requires an active transaction.");

        if (_db.Entry(payment).State ==
            EntityState.Detached)
            return false;

        if (payment.IsTestMode ||
            payment.Provider != "PayTR" ||
            payment.Currency != "TRY" ||
            payment.Status !=
                PaymentTransactionStatus.ReviewRequired ||
            payment.AmountMinor <= 0 ||
            payment.ReceivedAmountMinor !=
                verifiedAmountMinor ||
            payment.AmountMinor != verifiedAmountMinor ||
            !PayTrPaymentRules.MatchesEnvironment(
                payment.MerchantOid, false))
            return false;

        var target = await _targets.GetAsync(
            payment.BuyerUserId,
            payment.Purpose,
            payment.ReferenceId,
            ct);

        if (target is null ||
            target.AmountMinor != verifiedAmountMinor)
            return false;

        if (payment.Purpose ==
            PaymentPurpose.PetShopOrder)
        {
            var order = await _db.Set<Order>()
                .SingleOrDefaultAsync(x =>
                    x.Id == payment.ReferenceId &&
                    x.UserId == payment.BuyerUserId,
                    ct);

            if (order is null ||
                order.Status != "Pending" ||
                order.PaymentStatus != "Unpaid")
                return false;

            order.PaymentStatus = "Paid";
        }
        else if (payment.Purpose ==
                 PaymentPurpose.PetSitterBooking)
        {
            var booking =
                await _db.Set<PetSitterBooking>()
                    .SingleOrDefaultAsync(x =>
                        x.Id == payment.ReferenceId &&
                        x.UserId == payment.BuyerUserId,
                        ct);

            if (booking is null ||
                booking.Status != "Approved" ||
                booking.PaymentStatus != "Unpaid" ||
                booking.StartAtUtc <= DateTime.UtcNow)
                return false;

            booking.PaymentStatus = "Paid";
        }
        else
        {
            return false;
        }

        payment.Status = PaymentTransactionStatus.Paid;
        payment.PaidAtUtc = DateTime.UtcNow;

        // The caller must save and commit all changes
        // together after independent provider verification.

        return true;
    }
}
