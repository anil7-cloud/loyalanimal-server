using LoyalAnimal.Server.Data;
using Microsoft.EntityFrameworkCore;

namespace LoyalAnimal.Server.Services.Payments.Transfers;

internal sealed class PayTrTestSellerEntitlementService(
    AppDbContext db)
{
    internal async Task<long?> GetAsync(
        int shopId,
        long paymentId,
        CancellationToken ct)
    {
        if (shopId <= 0 || paymentId <= 0 ||
            db.Database.CurrentTransaction == null)
            return null;

        var shopExists = await db.Shops.AnyAsync(x =>
            x.Id == shopId &&
            x.IsApproved &&
            x.IsActive, ct);

        if (!shopExists)
            return null;

        var payment = await db.PaymentTransactions
            .AsNoTracking()
            .SingleOrDefaultAsync(x =>
                x.Id == paymentId &&
                x.IsTestMode &&
                x.Provider == "PayTR" &&
                x.Currency == "TRY" &&
                x.Purpose == "PetShopOrder" &&
                x.Status == "Paid", ct);

        if (payment == null ||
            payment.AmountMinor <= 0 ||
            payment.ReceivedAmountMinor != payment.AmountMinor ||
            payment.PaidAtUtc == null ||
            payment.RefundedAtUtc != null)
            return null;

        if (await db.PaymentRefunds.AnyAsync(x =>
            x.PaymentId == paymentId &&
            x.Status != "Rejected" &&
            x.Status != "Failed", ct))
            return null;

        var order = await db.Orders.AsNoTracking()
            .SingleOrDefaultAsync(x =>
                x.Id == payment.ReferenceId &&
                x.UserId == payment.BuyerUserId, ct);

        if (order == null ||
            order.Status is "Cancelled" or "Canceled")
            return null;

        var draft = await db.TestSellerDrafts
            .AsNoTracking()
            .SingleOrDefaultAsync(x =>
                x.PaymentId == paymentId &&
                x.ShopId == shopId &&
                x.VoidedAtUtc == null, ct);

        if (draft == null ||
            draft.SellerMinor <= 0 ||
            draft.CommissionMinor < 0 ||
            draft.WithholdingMinor < 0)
            return null;

        var items = await db.OrderItems.AsNoTracking()
            .Where(x =>
                x.OrderId == order.Id &&
                x.ShopId == shopId)
            .ToListAsync(ct);

        if (items.Count == 0)
            return null;

        try
        {
            long gross = 0;

            foreach (var item in items)
            {
                if (item.Quantity <= 0 ||
                    item.TotalPrice <= 0 ||
                    item.UnitPrice * item.Quantity != item.TotalPrice)
                    return null;

                if (!Finance.PayTrFinancialAmount.TryToMinor(
                    item.TotalPrice, out var minor))
                    return null;

                gross = checked(gross + minor);
            }

            var expected = checked(
                draft.SellerMinor +
                draft.CommissionMinor +
                draft.WithholdingMinor);

            if (gross != expected ||
                gross > payment.AmountMinor)
                return null;

            return draft.SellerMinor;
        }
        catch (OverflowException)
        {
            return null;
        }
    }
}
