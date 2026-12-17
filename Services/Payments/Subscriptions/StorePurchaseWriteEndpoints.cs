using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using LoyalAnimal.Server.Security;
using Microsoft.EntityFrameworkCore;

namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public static class StorePurchaseWriteEndpoints
{
    public static void Map(WebApplication app)
    {
        app.MapPost(
            "/api/payments/store/verify",
            VerifyAsync)
            .RequireAuthorization();
    }

    private static async Task<IResult> VerifyAsync(
        ClaimsPrincipal principal,
        StoreVerificationRequest request,
        StorePurchaseCoordinator coordinator,
        GooglePurchaseCompletionService completion,
        GoogleAcknowledgementOptions acknowledgementOptions,

        StorePurchaseApiOptions options,
        HttpContext context,
        CancellationToken ct)
    {
        context.Response.Headers["Cache-Control"] =
            "no-store";

        var userId =
            AuthenticatedUser.GetUserId(principal);

        if (userId is null || userId <= 0)
            return Results.Unauthorized();

        if (!options.Enabled)
            return Results.StatusCode(503);

        if (!StoreVerificationGuard.IsValid(
            userId.Value, request))
            return Results.BadRequest();

        try
        {

            if (request.Store == "Google" &&
                !acknowledgementOptions.Enabled)
                return Results.StatusCode(503);

            var accepted =
                await coordinator.CompleteAsync(
                    userId.Value,
                    request,
                    ct);

            if (!accepted)
                return Results.UnprocessableEntity(
                    new { Verified = false });


            if (request.Store == "Google")
            {
                if (!acknowledgementOptions.Enabled)
                    return Results.StatusCode(503);

                var completed = await completion.CompleteAsync(
                    userId.Value,
                    request,
                    ct);

                if (!completed)
                    return Results.StatusCode(503);
            }

            return Results.Ok(
                new { Verified = true });
        }
        catch (OperationCanceledException)
            when (!ct.IsCancellationRequested)
        {
            return Results.StatusCode(503);
        }
        catch (Exception ex) when (
            ex is HttpRequestException ||
            ex is CryptographicException ||
            ex is JsonException ||
            ex is DbUpdateException ||
            ex is System.Data.Common.DbException ||
            ex is InvalidOperationException ||
            ex is FormatException)
        {
            return Results.StatusCode(503);
        }
    }
}
