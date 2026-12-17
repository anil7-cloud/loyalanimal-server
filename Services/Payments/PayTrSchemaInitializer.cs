using Microsoft.Extensions.DependencyInjection;
using LoyalAnimal.Server.Data;

namespace LoyalAnimal.Server.Services.Payments;

public static class PayTrSchemaInitializer
{
    public static async Task InitializeAsync(
        IServiceProvider services,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        await using var scope =
            services.CreateAsyncScope();

        var db = scope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        await PaymentSchema.InitializeAsync(db, ct);

        // PAYTR CHECKOUT SCHEMA INITIALIZATION
        await PaymentCheckoutSchema.InitializeAsync(db, ct);
        await PaymentRefundSchema.InitializeAsync(db, ct);
        if (scope.ServiceProvider.GetRequiredService<PayTrOptions>().RefundSandbox)
            await Refunds.PayTrSandbox.InitializeAsync(db, ct);

    }
}
