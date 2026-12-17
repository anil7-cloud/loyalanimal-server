using LoyalAnimal.Server.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LoyalAnimal.Server.Services;

public sealed class PetSitterBookingExpirationWorker
    : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;

    private readonly ILogger<PetSitterBookingExpirationWorker>
        _logger;

    public PetSitterBookingExpirationWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<PetSitterBookingExpirationWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        using var timer =
            new PeriodicTimer(TimeSpan.FromMinutes(5));

        try
        {
            while (await timer.WaitForNextTickAsync(
                stoppingToken))
            {
                try
                {
                    await using var scope =
                        _scopeFactory.CreateAsyncScope();

                    var db = scope.ServiceProvider
                        .GetRequiredService<AppDbContext>();

                    var now = DateTime.UtcNow;

                    await using var transaction =
                        await db.Database.BeginTransactionAsync(
                            System.Data.IsolationLevel.Serializable,
                            stoppingToken);

                    var expired =
                        await db.PetSitterBookings
                            .Where(x =>
                                x.PaymentStatus == "Unpaid" &&
                                // PAYTR EXPIRATION PAYMENT GUARD
                                !db.PaymentTransactions.Any(p =>
                                    p.Purpose == "PetSitterBooking" &&
                                    p.ReferenceId == x.Id &&
                                    !p.IsTestMode &&
                                    p.Status != "Failed") &&

                                (x.Status == "Pending" ||
                                 x.Status == "Approved") &&
                                x.StartAtUtc <= now &&
                                !db.PetWalkSessions.Any(w =>
                                    w.BookingId == x.Id))
                            .ExecuteUpdateAsync(setters => setters
                                .SetProperty(
                                    x => x.Status,
                                    "Cancelled"),
                                stoppingToken);

                    await transaction.CommitAsync(
                        stoppingToken);

                    if (expired > 0)
                    {
                        _logger.LogInformation(
                            "Expired pet sitter bookings: {Count}",
                            expired);
                    }
                }
                catch (OperationCanceledException)
                    when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "Pet sitter booking expiration failed.");
                }
            }
        }
        catch (OperationCanceledException)
            when (stoppingToken.IsCancellationRequested)
        {
            // Normal application shutdown.
        }
    }
}
