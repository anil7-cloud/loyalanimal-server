using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LoyalAnimal.Server.Services;

public sealed class PetAiVideoExpirationWorker
    : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;

    private readonly ILogger<PetAiVideoExpirationWorker>
        _logger;

    public PetAiVideoExpirationWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<PetAiVideoExpirationWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(
            TimeSpan.FromMinutes(1));

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await using var scope =
                        _scopeFactory.CreateAsyncScope();

                    var service = scope.ServiceProvider
                        .GetRequiredService<
                            PetAiVideoStateService>();

                    var count =
                        await service.ExpirePendingAsync(
                            stoppingToken);

                    if (count > 0)
                    {
                        _logger.LogInformation(
                            "Expired pending video jobs: {Count}",
                            count);
                    }
                }
                catch (OperationCanceledException)
                    when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception)
                {
                    _logger.LogWarning(
                        "Video expiration cycle failed.");
                }

                if (!await timer.WaitForNextTickAsync(
                    stoppingToken))
                {
                    break;
                }
            }
        }
        catch (OperationCanceledException)
            when (stoppingToken.IsCancellationRequested)
        {
        }
    }
}
