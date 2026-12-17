using LoyalAnimal.Server.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using LoyalAnimal.Server.Data;

namespace LoyalAnimal.Server.Services.Payments;

public sealed class PayTrCheckoutService
{
    private readonly AppDbContext _db;
    private readonly PayTrOptions _options;
    private readonly PayTrCustomerService _customers;
    private readonly PayTrBasketService _baskets;
    private readonly PayTrTokenClient _tokens;
    private readonly PayTrCheckoutClaimService _claims;
    private readonly PayTrCheckoutCompletionService _completion;

    public PayTrCheckoutService(
        AppDbContext db,
        PayTrOptions options,
        PayTrCustomerService customers,
        PayTrBasketService baskets,
        PayTrTokenClient tokens,
        PayTrCheckoutClaimService claims,
        PayTrCheckoutCompletionService completion)
    {
        _db = db;
        _options = options;
        _customers = customers;
        _baskets = baskets;
        _tokens = tokens;
        _claims = claims;
        _completion = completion;
    }

    internal async Task<Uri?> CreateCheckoutAsync(
        long paymentId,
        int userId,
        HttpContext http,
        CancellationToken ct = default)
    {
        if (paymentId <= 0 || userId <= 0)
            return null;

        if (!_options.IsConfigured ||
            !_options.TestMode ||
            Environment.GetEnvironmentVariable(
                "PAYTR_TEST_CHECKOUT_ENABLED") != "true")
            return null;

        var ip = PayTrTrustedIpService.Resolve(http);

        if (ip is null)
            return null;

        var payment = await _db.PaymentTransactions
            .AsNoTracking()
            .SingleOrDefaultAsync(x =>
                x.Id == paymentId &&
                x.BuyerUserId == userId &&
                x.Provider == "PayTR" &&
                x.Currency == "TRY" &&
                x.Status == "Pending" &&
                x.IsTestMode &&
                x.Purpose == "PetShopOrder", ct);

        if (payment is null ||
            payment.AmountMinor <= 0 ||
            !PayTrPaymentRules.MatchesEnvironment(
                payment.MerchantOid, true))
            return null;

        var customer = await _customers.BuildAsync(
            payment, ip, ct);

        if (customer is null)
            return null;

        var basket = await _baskets.BuildAsync(
            payment, ct);

        if (basket is null || basket.Count == 0)
            return null;

        // PAYTR ATOMIC TOKEN FLOW

        var attemptId = await _claims.TryClaimAsync(
            paymentId, userId, ct);

        if (attemptId is null)
            return null;

        Uri checkoutUri;

        try
        {
            var token = await _tokens.CreateTokenAsync(
                payment, customer, basket, ct);

            checkoutUri =
                PayTrTokenClient.CreateCheckoutUri(token);
        }
        catch
        {
            using var recoveryTimeout =
                new CancellationTokenSource(
                    TimeSpan.FromSeconds(10));

            await _completion.CompleteAsync(
                paymentId,
                userId,
                attemptId,
                PaymentCheckoutStatus.Unknown,
                recoveryTimeout.Token);

            throw;
        }

        using var completionTimeout =
            new CancellationTokenSource(
                TimeSpan.FromSeconds(10));

        var completed = await _completion.CompleteAsync(
            paymentId,
            userId,
            attemptId,
            PaymentCheckoutStatus.TokenIssued,
            completionTimeout.Token);

        if (!completed)
            return null;

        return checkoutUri;
    }
}
