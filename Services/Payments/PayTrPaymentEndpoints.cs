using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using LoyalAnimal.Server.Data;
using LoyalAnimal.Server.Security;

namespace LoyalAnimal.Server.Services.Payments;

public static class PayTrPaymentEndpoints
{
    public static void MapPayTrPaymentEndpoints(
        this IEndpointRouteBuilder app)
    {

        // PAYTR CREATE PAYMENT ENDPOINT


        // PAYTR CHECKOUT ENDPOINT

        app.MapPost(
            "/payments/{id:long}/checkout",
            async (
                long id,
                HttpContext http,
                PayTrOptions options,
                PayTrCheckoutService checkout,
                CancellationToken ct) =>
            {
                http.Response.Headers["Cache-Control"] =
                    "no-store";

                http.Response.Headers["Pragma"] =
                    "no-cache";

                var userId =
                    AuthenticatedUser.GetUserId(http.User);

                if (userId is null)
                    return Results.Unauthorized();

                if (id <= 0)
                    return Results.BadRequest();

                if (!options.IsConfigured ||
                    !options.TestMode ||
                    Environment.GetEnvironmentVariable(
                        "PAYTR_TEST_CHECKOUT_ENABLED") != "true")
                {
                    return Results.StatusCode(503);
                }

                Uri? checkoutUri;

                try
                {
                    checkoutUri =
                        await checkout.CreateCheckoutAsync(
                            id,
                            userId.Value,
                            http,
                            ct);
                }
                catch (OperationCanceledException)
                    when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception)
                {
                    return Results.StatusCode(503);
                }

                if (checkoutUri is null)
                    return Results.Conflict(new
                    {
                        message = "Checkout is unavailable."
                    });

                return Results.Ok(new
                {
                    paymentId = id,
                    checkoutUrl = checkoutUri.AbsoluteUri,
                    isTestMode = true
                });
            })
            .RequireAuthorization();

        app.MapPost(
            "/payments/start",
            async (
                PayTrStartRequest request,
                HttpContext http,
                PayTrOptions options,
                PayTrPaymentCreationService creation,
                CancellationToken ct) =>
            {
                http.Response.Headers["Cache-Control"] =
                    "no-store";

                var userId =
                    AuthenticatedUser.GetUserId(http.User);

                if (userId is null)
                    return Results.Unauthorized();

                if (request.ReferenceId <= 0 ||
                    (request.Purpose != "PetShopOrder" &&
                     request.Purpose != "PetSitterBooking"))
                    return Results.BadRequest();

                // Checkout and customer validation only support shop orders.
                // Do not leave an unusable pending payment for a booking.
                if (request.Purpose != "PetShopOrder")
                    return Results.Conflict(new { message = "Bu işlem için ödeme ekranı kullanılamıyor." });

                // Only explicitly enabled test requests.
                if (!options.IsConfigured ||
                    !options.TestMode ||
                    Environment.GetEnvironmentVariable(
                        "PAYTR_TEST_CHECKOUT_ENABLED") != "true")
                    return Results.StatusCode(503);

                LoyalAnimal.Server.Models.PaymentTransaction? payment;
                try
                {
                    payment = await creation.CreateAsync(userId.Value, request.Purpose, request.ReferenceId, ct);
                }
                catch (Exception e) when (Refunds.PayTrRefundConflictRules.IsWriteConflict(e))
                {
                    return Results.Conflict();
                }

                if (payment is null)
                    return Results.Conflict(new
                    {
                        message =
                            "Odeme kaydi olusturulamadi."
                    });

                return Results.Ok(new
                {
                    payment.Id,
                    payment.Purpose,
                    payment.ReferenceId,
                    payment.AmountMinor,
                    payment.Currency,
                    payment.Status,
                    payment.IsTestMode
                });
            })
            .RequireAuthorization();


        // PAYTR CALLBACK ENDPOINT

        app.MapPost(
            "/payments/paytr/callback",
            async (
                HttpContext http,
                PayTrOptions options,
                PayTrCallbackService callbacks,
                CancellationToken ct) =>
            {
                http.Response.Headers["Cache-Control"] =
                    "no-store";

                if (!options.IsConfigured ||
                    !options.TestMode)
                    return Results.StatusCode(503);

                if (!http.Request.HasFormContentType)
                    return Results.BadRequest();

                var sizeFeature = http.Features.Get<
                    Microsoft.AspNetCore.Http.Features
                        .IHttpMaxRequestBodySizeFeature>();

                if (sizeFeature is null ||
                    sizeFeature.IsReadOnly)
                    return Results.StatusCode(503);

                sizeFeature.MaxRequestBodySize = 16384;

                if (http.Request.ContentLength > 16384)
                    return Results.StatusCode(413);

                IFormCollection form;

                try
                {
                    form = await http.Request.ReadFormAsync(ct);
                }
                catch (InvalidDataException)
                {
                    return Results.BadRequest();
                }
                catch (BadHttpRequestException)
                {
                    return Results.BadRequest();
                }

                if (form.Files.Count != 0)
                    return Results.BadRequest();

                foreach (var field in new[]
                {
                    "merchant_oid",
                    "status",
                    "total_amount",
                    "hash"
                })
                {
                    if (!form.TryGetValue(field, out var value) ||
                        value.Count != 1 ||
                        string.IsNullOrWhiteSpace(value[0]))
                        return Results.BadRequest();
                }

                var result = await callbacks.ProcessAsync(
                    form["merchant_oid"].ToString(),
                    form["status"].ToString(),
                    form["total_amount"].ToString(),
                    form["hash"].ToString(),
                    ct);

                if (result is
                    PayTrCallbackResult.InvalidSignature or
                    PayTrCallbackResult.InvalidEnvironment)
                    return Results.BadRequest();

                if (result ==
                    PayTrCallbackResult.PaymentNotFound)
                    return Results.NotFound();

                if (result is
                    PayTrCallbackResult.Recorded or
                    PayTrCallbackResult.Duplicate)
                    return Results.Text("OK", "text/plain");

                return Results.StatusCode(503);
            })
            .AllowAnonymous();

        app.MapGet(
            "/payments/{id:long}",
            async (
                long id,
                HttpContext http,
                AppDbContext db,
                PayTrPaymentRecoveryService recovery,
                PayTrOptions options,
                CancellationToken ct) =>
            {
                http.Response.Headers["Cache-Control"] =
                    "no-store";

                var userId =
                    AuthenticatedUser.GetUserId(http.User);

                if (userId is null)
                    return Results.Unauthorized();

                if (id <= 0)
                    return Results.BadRequest();

                if (!options.IsConfigured)
                    return Results.StatusCode(503);

                var payment = await db.PaymentTransactions
                    .AsNoTracking()
                    .Where(x =>
                        x.Id == id &&
                        x.BuyerUserId == userId.Value &&
                        x.IsTestMode == options.TestMode &&
                        x.Provider == "PayTR")
                    .SingleOrDefaultAsync(ct);

                if (payment is null) return Results.NotFound();
                await recovery.ApplyReviewStatusAsync(payment, ct);
                return Results.Ok(new
                {
                    payment.Id, payment.Purpose, payment.ReferenceId, payment.AmountMinor,
                    payment.Currency, payment.Status, payment.CheckoutStatus, payment.IsTestMode,
                    payment.CreatedAtUtc, payment.PaidAtUtc
                });
            })
            .RequireAuthorization();
    }
}


public sealed record PayTrStartRequest(
    string Purpose,
    long ReferenceId);
