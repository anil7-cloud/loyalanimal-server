using LoyalAnimal.Server.Services.Payments.Refunds;
using Microsoft.Extensions.DependencyInjection;

namespace LoyalAnimal.Server.Services.Payments.Idempotency;

public sealed class PayTrResilientRefundService
{
    private readonly IServiceScopeFactory _scopeFactory;

    public PayTrResilientRefundService(
        IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    internal async Task<T> ExecuteReservationAsync<T>(
        Func<PayTrIdempotentRefundService,
            CancellationToken, Task<T>> reserve,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(reserve);

        return await PayTrRefundRetryExecutor.ExecuteAsync(
            async token =>
            {
                await using var scope =
                    _scopeFactory.CreateAsyncScope();

                var service = scope.ServiceProvider
                    .GetRequiredService<PayTrIdempotentRefundService>();

                return await reserve(service, token);
            },
            PayTrRefundConflictRules.IsWriteConflict,
            ct);
    }

    internal Task<LoyalAnimal.Server.Services.Payments.Idempotency.PayTrIdempotentRefundResult> ReserveWithRetryAsync(
        int userId,
        long paymentId,
        long amountMinor,
        string reason,
        string idempotencyKey,
        CancellationToken ct = default)
    {
        return ExecuteReservationAsync(
            (service, token) => service.ReserveAsync(
                userId,
                paymentId,
                amountMinor,
                reason,
                idempotencyKey,
                token),
            ct);
    }

}
