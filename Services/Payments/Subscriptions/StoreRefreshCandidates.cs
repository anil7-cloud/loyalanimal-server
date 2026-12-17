using Microsoft.EntityFrameworkCore;
using LoyalAnimal.Server.Data;
using LoyalAnimal.Server.Models;

namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public sealed class StoreRefreshCandidates(
    AppDbContext db)
{
    public async Task<List<StoreSubscription>> ReadAsync(
        long afterId = 0,
        CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var options = new StoreLifecycleOptions();
        var threshold = now.Subtract(options.RefreshInterval);

        return await db.Set<StoreSubscription>()
            .AsNoTracking()
            .Where(x =>
                x.Id > afterId &&
                x.UserId > 0 &&
                x.ProviderVerified &&
                !x.Revoked &&
                !x.Refunded &&
                !x.Sandbox &&
                (x.Store == "Apple" ||
                 x.Store == "Google") &&
                (x.VerifiedAtUtc <= threshold ||
                 x.VerifiedAtUtc > now ||
                 x.ExpiresAtUtc <= now))
            .OrderBy(x => x.Id)
            .Take(options.BatchSize)
            .ToListAsync(ct);
    }
}
