using System.Security.Claims;
using LoyalAnimal.Server.Security;

namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public static class StoreSubscriptionEndpoints
{
    public static void Map(WebApplication app)
    {
        var group = app.MapGroup(
            "/api/payments/store")
            .RequireAuthorization();

        group.MapGet(
            "/entitlement",
            GetEntitlementAsync);

        group.MapGet(
            "/account-binding",
            GetAccountBinding);
    }

    private static async Task<IResult> GetEntitlementAsync(
        ClaimsPrincipal principal,
        StoreEntitlementService service,
        HttpContext context,
        CancellationToken ct)
    {
        context.Response.Headers["Cache-Control"] =
            "no-store";

        var userId =
            AuthenticatedUser.GetUserId(principal);

        if (userId is null || userId <= 0)
            return Results.Unauthorized();

        var plan = await service.GetPlanAsync(
            userId.Value, ct);

        return Results.Ok(
            StoreEntitlementResponse.Create(plan));
    }

    private static IResult GetAccountBinding(
        ClaimsPrincipal principal,
        StoreAccountBinding binding,
        StoreProviderOptions options,
        StorePurchaseApiOptions purchaseOptions,
        GoogleAcknowledgementOptions acknowledgementOptions,
        HttpContext context)
    {
        context.Response.Headers["Cache-Control"] =
            "no-store";

        var userId =
            AuthenticatedUser.GetUserId(principal);

        if (userId is null || userId <= 0)
            return Results.Unauthorized();

        if (!purchaseOptions.Enabled)
            return Results.StatusCode(503);

        var lifecycle = new StoreLifecycleOptions();

        if (lifecycle.Enabled)
        {
            var encryptionKey = lifecycle.ReadEncryptionKey();

            if (encryptionKey is null)
                return Results.StatusCode(503);

            System.Security.Cryptography
                .CryptographicOperations.ZeroMemory(encryptionKey);
        }

        var appleReady = options.AppleConfigured;

        if (appleReady)
        {
            try
            {
                using var root = new AppleTrustedRoot().Load();
            }
            catch (Exception ex) when (
                ex is InvalidOperationException ||
                ex is System.Security.Cryptography.CryptographicException ||
                ex is System.IO.IOException ||
                ex is UnauthorizedAccessException ||
                ex is ArgumentException)
            {
                appleReady = false;
            }
        }

        var googleReady =
            options.GoogleConfigured &&
            acknowledgementOptions.Enabled;

        if (!appleReady && !googleReady)
            return Results.StatusCode(503);

        try
        {
            return Results.Ok(new
            {
                AppleAccountToken =
                    appleReady
                        ? binding.AppleAccountToken(
                            userId.Value).ToString()
                        : null,

                GoogleAccountId =
                    googleReady
                        ? binding.GoogleAccountId(
                            userId.Value)
                        : null
            });
        }
        catch (Exception ex) when (
            ex is InvalidOperationException ||
            ex is FormatException)
        {
            return Results.StatusCode(503);
        }
    }
}
