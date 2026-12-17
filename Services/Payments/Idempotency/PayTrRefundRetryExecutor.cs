namespace LoyalAnimal.Server.Services.Payments.Idempotency;

public static class PayTrRefundRetryExecutor
{
    public static async Task<T> ExecuteAsync<T>(
        Func<CancellationToken, Task<T>> operation,
        Func<Exception, bool> isWriteConflict,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(isWriteConflict);

        for (int attempt = 1; ; attempt++)
        {
            ct.ThrowIfCancellationRequested();

            try
            {
                return await operation(ct);
            }
            catch (Exception ex)
                when (ex is not OperationCanceledException
                    && PayTrRefundRetryPolicy.CanRetry(
                        attempt,
                        isWriteConflict(ex),
                        ct.IsCancellationRequested))
            {
                var delay =
                    PayTrRefundRetryPolicy.DelayMilliseconds(attempt)
                    + Random.Shared.Next(0, 25);

                await Task.Delay(delay, ct);
            }
        }
    }
}
