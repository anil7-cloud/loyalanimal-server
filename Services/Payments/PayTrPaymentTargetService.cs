using Microsoft.EntityFrameworkCore;
using LoyalAnimal.Server.Data;
using LoyalAnimal.Server.Models;
using LoyalAnimal.Shared;

namespace LoyalAnimal.Server.Services.Payments;

public sealed record PayTrPaymentTarget(
    int BuyerUserId,
    string Purpose,
    long ReferenceId,
    long AmountMinor);

public sealed class PayTrPaymentTargetService
{
    private readonly AppDbContext _db;

    public PayTrPaymentTargetService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<PayTrPaymentTarget?> GetAsync(
        int userId,
        string purpose,
        long referenceId,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        if (userId <= 0 ||
            referenceId <= 0 ||
            referenceId > int.MaxValue)
            return null;

        if (!await _db.Users.AnyAsync(
            x => x.Id == userId, ct))
            return null;

        if (purpose == PaymentPurpose.PetShopOrder)
        {
            var order = await _db.Set<Order>()
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    x => x.Id == referenceId &&
                         x.UserId == userId,
                    ct);

            if (order is null ||
                order.Status != "Pending" ||
                order.PaymentStatus != "Unpaid" ||
                order.TotalAmount <= 0)
                return null;

            var items = await _db.Set<OrderItem>()
                .AsNoTracking()
                .Where(x => x.OrderId == order.Id)
                .ToListAsync(ct);

            if (items.Count == 0 ||
                items.Count > 100)
                return null;

            decimal total = 0;

            foreach (var item in items)
            {
                if (item.Quantity <= 0 ||
                    item.UnitPrice <= 0 ||
                    item.TotalPrice !=
                        item.UnitPrice * item.Quantity)
                    return null;

                total += item.TotalPrice;
            }

            if (total != order.TotalAmount)
                return null;

            return new PayTrPaymentTarget(
                userId,
                purpose,
                referenceId,
                PayTrPaymentRules.ToMinorUnits(total));
        }

        if (purpose == PaymentPurpose.PetSitterBooking)
        {
            var booking =
                await _db.Set<PetSitterBooking>()
                    .AsNoTracking()
                    .SingleOrDefaultAsync(
                        x => x.Id == referenceId &&
                             x.UserId == userId,
                        ct);

            if (booking is null ||
                booking.Status != "Approved" ||
                booking.PaymentStatus != "Unpaid" ||
                booking.Currency != "TRY" ||
                booking.TotalPrice <= 0 ||
                booking.StartAtUtc <= DateTime.UtcNow)
                return null;

            return new PayTrPaymentTarget(
                userId,
                purpose,
                referenceId,
                PayTrPaymentRules.ToMinorUnits(
                    booking.TotalPrice));
        }

        return null;
    }
}
