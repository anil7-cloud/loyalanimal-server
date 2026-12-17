using Microsoft.EntityFrameworkCore;
using LoyalAnimal.Server.Data;
using LoyalAnimal.Server.Models;

namespace LoyalAnimal.Server.Services.Payments;

public sealed class PayTrCheckoutClaimService
{
    private readonly AppDbContext _db;
    private readonly PayTrOptions _options;

    public PayTrCheckoutClaimService(
        AppDbContext db,
        PayTrOptions options)
    {
        _db = db;
        _options = options;
    }

    internal async Task<string?> TryClaimAsync(
        long paymentId,
        int userId,
        CancellationToken ct = default)
    {
        if (paymentId <= 0 || userId <= 0)
            return null;

        if (!_options.IsConfigured ||
            !_options.TestMode ||
            Environment.GetEnvironmentVariable(
                "PAYTR_TEST_CHECKOUT_ENABLED") != "true")
            return null;

        var attemptId = Guid.NewGuid().ToString("N");
        var now = DateTime.UtcNow;

        var affected = await _db.PaymentTransactions
            .Where(x =>
                x.Id == paymentId &&
                x.BuyerUserId == userId &&
                x.Provider == "PayTR" &&
                x.Currency == "TRY" &&
                x.Purpose == "PetShopOrder" &&
                x.IsTestMode &&
                x.AmountMinor > 0 &&
                x.Status == "Pending" &&
                x.CheckoutStatus ==
                    PaymentCheckoutStatus.NotStarted &&
                x.CheckoutAttemptId == null &&
                x.CheckoutStartedAtUtc == null &&
                x.CheckoutCompletedAtUtc == null &&
                x.LastCallbackAtUtc == null &&
                x.ReceivedAmountMinor == null &&
                x.PaidAtUtc == null &&
                x.FailedAtUtc == null &&
                x.RefundedAtUtc == null &&
                !_db.PaymentTransactions.Any(prior =>
                    prior.Id < x.Id && prior.IsTestMode && prior.Purpose == x.Purpose &&
                    prior.ReferenceId == x.ReferenceId && prior.Status == "Failed" &&
                    (prior.ReceivedAmountMinor == null || prior.ReceivedAmountMinor != 0)))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(
                    x => x.CheckoutStatus,
                    PaymentCheckoutStatus.Processing)
                .SetProperty(
                    x => x.CheckoutAttemptId,
                    attemptId)
                .SetProperty(
                    x => x.CheckoutStartedAtUtc,
                    now), ct);

        return affected == 1 ? attemptId : null;
    }
}
