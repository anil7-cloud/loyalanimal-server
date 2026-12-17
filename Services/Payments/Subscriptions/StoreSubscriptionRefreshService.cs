using LoyalAnimal.Server.Models;
using System.Security.Cryptography;
using System.Text.Json;

namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public sealed class StoreSubscriptionRefreshService(
    AppleSubscriptionRefreshService apple,
    GoogleSubscriptionRefreshService google,
    StoreLifecycleOptions options)
{
    public async Task<StoreLifecycleResult> RefreshAsync(
        StoreSubscription subscription,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        if (!options.Enabled)
            return StoreLifecycleResult.Unknown;

        try
        {
            return subscription.Store switch
            {
                "Apple" => await apple.RefreshAsync(
                    subscription, ct),

                "Google" => await google.RefreshAsync(
                    subscription, ct),

                _ => StoreLifecycleResult.Unknown
            };
        }
        catch (OperationCanceledException)
            when (!ct.IsCancellationRequested)
        {
            return StoreLifecycleResult.TemporaryFailure;
        }
        catch (Exception ex) when (
            ex is HttpRequestException ||
            ex is CryptographicException ||
            ex is JsonException ||
            ex is FormatException ||
            ex is InvalidOperationException)
        {
            return StoreLifecycleResult.TemporaryFailure;
        }
    }
}
