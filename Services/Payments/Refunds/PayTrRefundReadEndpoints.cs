using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using LoyalAnimal.Server.Data;
using LoyalAnimal.Server.Security;

namespace LoyalAnimal.Server.Services.Payments.Refunds;

public static class PayTrRefundReadEndpoints
{
    public static void MapPayTrRefundReadEndpoints(
        this IEndpointRouteBuilder app, bool testMode = false)
    {
        app.MapGet(
            PayTrRefundRoutes.History,
            async (
                long paymentId,
                int? page,
                HttpContext http,
                PayTrRefundApiOptions options,
                PayTrRefundReadService service,
                CancellationToken ct) =>
            {
                http.Response.Headers["Cache-Control"] =
                    "no-store";

                var userId =
                    AuthenticatedUser.GetUserId(http.User);

                if (userId is not int uid || uid <= 0)
                    return Results.Unauthorized();

                if (!options.ReadEnabled)
                    return Results.StatusCode(503);

                int requestedPage = page ?? 1;

                if (paymentId <= 0
                    || !PayTrRefundInputRules.IsValidPage(
                        requestedPage))
                    return Results.BadRequest();

                var result = await service.GetAsync(
                    uid, paymentId, requestedPage, ct, testMode);

                return result == null
                    ? Results.NotFound()
                    : Results.Ok(result);
            })
            .RequireAuthorization();

        app.MapGet(
            PayTrRefundRoutes.Detail,
            async (
                long refundId,
                HttpContext http,
                PayTrRefundApiOptions options,
                PayTrRefundDetailService service,
                CancellationToken ct) =>
            {
                http.Response.Headers["Cache-Control"] =
                    "no-store";

                var userId =
                    AuthenticatedUser.GetUserId(http.User);

                if (userId is not int uid || uid <= 0)
                    return Results.Unauthorized();

                if (!options.ReadEnabled)
                    return Results.StatusCode(503);

                if (refundId <= 0)
                    return Results.BadRequest();

                var result = await service.GetAsync(
                    uid, refundId, ct, testMode);

                return result == null
                    ? Results.NotFound()
                    : Results.Ok(result);
            })
            .RequireAuthorization();
    }
}
