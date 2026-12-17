using System.Net;
using Microsoft.EntityFrameworkCore;
using LoyalAnimal.Server.Data;
using LoyalAnimal.Server.Models;
using LoyalAnimal.Shared;

namespace LoyalAnimal.Server.Services.Payments;

public sealed class PayTrCustomerService
{
    private readonly AppDbContext _db;

    public PayTrCustomerService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<PayTrCustomer?> BuildAsync(
        PaymentTransaction payment,
        IPAddress? trustedClientIp,
        CancellationToken ct = default)
    {
        if (payment is null ||
            payment.Id <= 0 ||
            payment.BuyerUserId <= 0 ||
            payment.ReferenceId <= 0 ||
            payment.Provider != "PayTR" ||
            payment.Status != "Pending" ||
            trustedClientIp is null)
            return null;

        if (trustedClientIp.IsIPv4MappedToIPv6)
            trustedClientIp = trustedClientIp.MapToIPv4();

        // PAYTR PUBLIC IP GUARD
        if (!PayTrClientIpValidator.IsPublicAddress(
            trustedClientIp))
            return null;

        var user = await _db.Users
            .AsNoTracking()
            .Where(x =>
                x.Id == payment.BuyerUserId &&
                x.IsEmailVerified)
            .Select(x => new
            {
                x.Email
            })
            .SingleOrDefaultAsync(ct);

        if (user is null)
            return null;

        if (payment.Purpose == PaymentPurpose.PetShopOrder)
        {
            var order = await _db.Set<Order>()
                .AsNoTracking()
                .SingleOrDefaultAsync(x =>
                    x.Id == payment.ReferenceId &&
                    x.UserId == payment.BuyerUserId &&
                    x.Status == "Pending" &&
                    x.PaymentStatus == "Unpaid", ct);

            if (order is null)
                return null;

            var address = string.Join(", ",
                order.ShippingAddress,
                order.ShippingDistrict,
                order.ShippingCity);

            var customer = new PayTrCustomer(
                user.Email,
                order.ShippingFullName,
                address,
                order.ShippingPhone,
                trustedClientIp.ToString());

            return PayTrCustomerValidator.IsValid(customer)
                ? customer
                : null;
        }

        return null;
    }
}
