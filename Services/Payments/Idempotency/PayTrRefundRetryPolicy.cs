namespace LoyalAnimal.Server.Services.Payments.Idempotency;

public static class PayTrRefundRetryPolicy
{
    public const int MaxAttempts = 5;

    public static bool CanRetry(
        int attempt,
        bool writeConflict,
        bool cancellationRequested)
    {
        return attempt >= 1
            && attempt < MaxAttempts
            && writeConflict
            && !cancellationRequested;
    }

    public static int DelayMilliseconds(int attempt)
    {
        if (attempt < 1 || attempt >= MaxAttempts)
            throw new ArgumentOutOfRangeException(nameof(attempt));

        return 25 * (1 << (attempt - 1));
    }
}
