
using LoyalAnimal.Server.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace LoyalAnimal.Server.Services.Payments.Refunds;

public static class PayTrRefundWriteEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        app.MapPost(
            "/payments/{paymentId:long}/refunds",
            async (
                long paymentId,
                PayTrIdempotentRefundApiRequest? request,
                HttpContext http,
                PayTrRefundApiOptions options,
                PayTrRefundApiReservationService reservation,
                PayTrRefundDetailService detail,
                CancellationToken ct) =>
            {
                http.Response.Headers["Cache-Control"] = "no-store";

                var userId = AuthenticatedUser.GetUserId(http.User);

                if (userId is not int uid || uid <= 0)
                    return Results.Unauthorized();

                if (!options.WriteEnabled)
                    return Results.StatusCode(503);

                if (!PayTrIdempotentRefundApiRules.IsValid(
                        uid, paymentId, request))
                    return Results.BadRequest();

                var result = await reservation.ReserveAsync(
                    uid, paymentId, request!, ct);

                var status = PayTrRefundHttpResultRules.StatusCode(
                    result.Status.ToString(),
                    result.RefundId);

                if (status == 409)
                    return Results.Conflict();

                if (status == 503 || result.RefundId is not long id)
                    return Results.StatusCode(503);

                var response = await detail.GetAsync(
                    uid, id, ct, false);

                if (response == null)
                    return Results.StatusCode(503);

                return Results.Json(
                    response,
                    statusCode: status);
            })
            .RequireAuthorization();
    }
}
