using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public sealed class StoreLifecycleWorker(
    IServiceScopeFactory scopes,
    ILogger<StoreLifecycleWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        if (!new StoreLifecycleOptions().Enabled)
            return;

        if (!string.Equals(
            Environment.GetEnvironmentVariable(
                "STORE_LIFECYCLE_WORKER_ENABLED"),
            "true",
            StringComparison.OrdinalIgnoreCase))
            return;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunCycleAsync(stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception)
            {
                logger.LogWarning(
                    "Subscription refresh cycle failed.");
            }

            await Task.Delay(
                new StoreLifecycleOptions().RefreshInterval,
                stoppingToken);
        }
    }

    private async Task RunCycleAsync(
        CancellationToken ct)
    {
        long afterId = 0;

        for (var page = 0; page < 100; page++)
        {
            ct.ThrowIfCancellationRequested();

            using var scope = scopes.CreateScope();

            var candidates = scope.ServiceProvider
                .GetRequiredService<StoreRefreshCandidates>();

            var rows = await candidates.ReadAsync(
                afterId, ct);

            if (rows.Count == 0)
                break;

            foreach (var row in rows)
            {
                ct.ThrowIfCancellationRequested();

                afterId = row.Id;

                try
                {
                    using var itemScope =
                        scopes.CreateScope();

                    var refresh = itemScope.ServiceProvider
                        .GetRequiredService<
                            StoreSubscriptionRefreshService>();

                    var result = await refresh.RefreshAsync(
                        row, ct);

                    logger.LogInformation(
                        "Subscription refresh result: {Result}",
                        result);
                }
                catch (OperationCanceledException)
                    when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception)
                {
                    logger.LogWarning(
                        "Subscription refresh failed.");
                }

                await Task.Delay(
                    TimeSpan.FromMilliseconds(250), ct);
            }

            if (rows.Count < new StoreLifecycleOptions().BatchSize)
                break;
        }
    }
}
