using Microsoft.EntityFrameworkCore;
using LoyalAnimal.Server.Data;
using LoyalAnimal.Server.Models;
using LoyalAnimal.Shared;

namespace LoyalAnimal.Server.Services.Payments;

public sealed class PayTrBasketService
{
    private readonly AppDbContext _db;
    private readonly PayTrPaymentTargetService _targets;

    public PayTrBasketService(
        AppDbContext db,
        PayTrPaymentTargetService targets)
    {
        _db = db;
        _targets = targets;
    }

    public async Task<IReadOnlyList<PayTrBasketItem>?> BuildAsync(
        PaymentTransaction payment,
        CancellationToken ct = default)
    {
        if (payment is null ||
            payment.Id <= 0 ||
            payment.Provider != "PayTR" ||
            payment.Currency != "TRY" ||
            payment.Status != "Pending")
            return null;

        var target = await _targets.GetAsync(
            payment.BuyerUserId,
            payment.Purpose,
            payment.ReferenceId,
            ct);

        if (target is null ||
            target.AmountMinor != payment.AmountMinor)
            return null;

        var basket = new List<PayTrBasketItem>();

        if (payment.Purpose == PaymentPurpose.PetShopOrder)
        {
            var items = await _db.Set<OrderItem>()
                .AsNoTracking()
                .Where(x => x.OrderId == payment.ReferenceId)
                .OrderBy(x => x.Id)
                .Take(101)
                .ToListAsync(ct);

            if (items.Count == 0 || items.Count > 100)
                return null;

            foreach (var item in items)
            {
                if (string.IsNullOrWhiteSpace(item.ProductName) ||
                    item.ProductName.Length > 200 ||
                    item.ProductName.Any(char.IsControl) ||
                    item.Quantity <= 0 ||
                    item.Quantity > 1000 ||
                    item.UnitPrice <= 0 ||
                    item.TotalPrice != item.UnitPrice * item.Quantity)
                    return null;

                basket.Add(new PayTrBasketItem(
                    item.ProductName,
                    item.UnitPrice,
                    item.Quantity));
            }
        }
        else if (
            payment.Purpose == PaymentPurpose.PetSitterBooking)
        {
            basket.Add(new PayTrBasketItem(
                "Evcil hayvan bakim hizmeti",
                PayTrPaymentRules.FromMinorUnits(
                    target.AmountMinor),
                1));
        }
        else
        {
            return null;
        }

        try
        {
            long total = 0;

            foreach (var item in basket)
            {
                total = checked(total +
                    checked(
                        PayTrPaymentRules.ToMinorUnits(
                            item.UnitPrice) * item.Quantity));
            }

            if (total != payment.AmountMinor)
                return null;
        }
        catch (OverflowException)
        {
            return null;
        }
        catch (ArgumentException)
        {
            return null;
        }

        return basket;
    }
}
