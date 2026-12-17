using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using LoyalAnimal.Server.Data;
using LoyalAnimal.Server.Security;

namespace LoyalAnimal.Server.Services.Payments;

public static class PayTrRecoveryEndpoints
{
    public static void MapPayTrRecoveryEndpoints(
        this IEndpointRouteBuilder app)
    {
        app.MapGet(
            "/payments/orders/{orderId:long}/latest",
            async (
                long orderId,
                HttpContext http,
                PayTrOptions options,
                PayTrPaymentRecoveryService recovery,
                CancellationToken ct) =>
            {
                http.Response.Headers["Cache-Control"] =
                    "no-store";

                var userId =
                    AuthenticatedUser.GetUserId(http.User);

                if (!userId.HasValue)
                    return Results.Unauthorized();

                if (orderId <= 0)
                    return Results.BadRequest();

                if (!options.IsConfigured
                    || !options.TestMode)
                    return Results.StatusCode(503);

                var payment = await recovery.FindAsync(
                    userId.Value,
                    orderId,
                    ct);

                if (payment == null)
                    return Results.NotFound();

                return Results.Ok(new
                {
                    payment.Id,
                    payment.Purpose,
                    payment.ReferenceId,
                    payment.AmountMinor,
                    payment.Currency,
                    payment.Status,
                    CanRetry = payment.Status == "Failed" && payment.FailedAtUtc.HasValue &&
                        payment.LastCallbackAtUtc.HasValue && payment.ReceivedAmountMinor == 0 &&
                        !payment.PaidAtUtc.HasValue && !payment.RefundedAtUtc.HasValue,
                    payment.IsTestMode,
                    payment.CheckoutStatus,
                    payment.CreatedAtUtc,
                    payment.PaidAtUtc
                });
            })
            .RequireAuthorization();
    }
}
