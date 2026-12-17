namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public static class StoreRefreshSchedule
{
    public static bool IsDue(
        DateTime verifiedAtUtc,
        DateTime expiresAtUtc,
        DateTime nowUtc,
        bool revoked,
        bool refunded,
        bool sandbox)
    {
        if (revoked || refunded || sandbox)
            return false;

        if (verifiedAtUtc > nowUtc)
            return true;

        if (expiresAtUtc <= nowUtc)
            return true;

        return nowUtc - verifiedAtUtc >=
            new StoreLifecycleOptions().RefreshInterval;
    }

    public static TimeSpan RetryDelay(int attempts)
    {
        var count = Math.Clamp(attempts, 0, 6);

        return TimeSpan.FromMinutes(
            Math.Min(60, Math.Pow(2, count)));
    }
}
