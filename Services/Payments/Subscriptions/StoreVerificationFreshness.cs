namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public static class StoreVerificationFreshness
{
    public static readonly TimeSpan MaximumAge =
        TimeSpan.FromHours(24);

    public static bool RequiresRefresh(
        DateTime verifiedAtUtc,
        DateTime nowUtc)
    {
        if (verifiedAtUtc.Kind != DateTimeKind.Utc ||
            nowUtc.Kind != DateTimeKind.Utc)
            return true;

        if (verifiedAtUtc == DateTime.MinValue ||
            verifiedAtUtc > nowUtc)
            return true;

        return nowUtc - verifiedAtUtc >= MaximumAge;
    }

    public static bool CanGrantAccess(
        DateTime purchasedAtUtc,
        DateTime expiresAtUtc,
        DateTime verifiedAtUtc,
        DateTime nowUtc,
        bool providerVerified,
        bool revoked,
        bool refunded,
        bool sandbox)
    {
        if (!providerVerified ||
            revoked ||
            refunded ||
            sandbox)
            return false;

        if (purchasedAtUtc > nowUtc ||
            expiresAtUtc <= nowUtc ||
            expiresAtUtc <= purchasedAtUtc ||
            verifiedAtUtc < purchasedAtUtc)
            return false;

        return !RequiresRefresh(
            verifiedAtUtc,
            nowUtc);
    }
}
