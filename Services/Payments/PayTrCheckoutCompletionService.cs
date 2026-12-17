using Microsoft.EntityFrameworkCore;
using LoyalAnimal.Server.Data;
using LoyalAnimal.Server.Models;

namespace LoyalAnimal.Server.Services.Payments;

public sealed class PayTrCheckoutCompletionService
{
    private readonly AppDbContext _db;

    public PayTrCheckoutCompletionService(
        AppDbContext db)
    {
        _db = db;
    }

    internal async Task<bool> CompleteAsync(
        long paymentId,
        int userId,
        string attemptId,
        string nextStatus,
        CancellationToken ct = default)
    {
        if (paymentId <= 0 || userId <= 0)
            return false;

        if (!Guid.TryParseExact(
            attemptId, "N", out _))
            return false;

        if (!PaymentCheckoutStatus.CanTransition(
            PaymentCheckoutStatus.Processing,
            nextStatus))
            return false;

        var now = DateTime.UtcNow;

        var affected = await _db.PaymentTransactions
            .Where(x =>
                x.Id == paymentId &&
                x.BuyerUserId == userId &&
                x.Provider == "PayTR" &&
                x.IsTestMode &&
                x.Purpose == "PetShopOrder" &&
                x.CheckoutStatus ==
                    PaymentCheckoutStatus.Processing &&
                x.CheckoutAttemptId == attemptId &&
                x.CheckoutStartedAtUtc != null &&
                x.CheckoutCompletedAtUtc == null)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(
                    x => x.CheckoutStatus,
                    nextStatus)
                .SetProperty(
                    x => x.CheckoutCompletedAtUtc,
                    now), ct);

        return affected == 1;
    }
}
