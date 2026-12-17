namespace LoyalAnimal.Server.Services;

public interface IPetAiVideoProvider
{
    bool IsConfigured { get; }

    Task<PetAiVideoSubmission> SubmitAsync(
        byte[] imageBytes,
        string mimeType,
        string idempotencyKey,
        CancellationToken cancellationToken = default);

    Task<PetAiVideoProviderResult> GetStatusAsync(
        string providerJobId,
        CancellationToken cancellationToken = default);

    Task<bool> CancelAsync(
        string providerJobId,
        CancellationToken cancellationToken = default);
}

public sealed record PetAiVideoSubmission(
    string ProviderJobId);

public enum PetAiVideoProviderStatus
{
    Pending,
    Processing,
    Completed,
    Failed,
    Cancelled
}

public sealed record PetAiVideoProviderResult(
    PetAiVideoProviderStatus Status,
    string? OutputReference = null,
    string? ErrorCode = null);

public sealed class DisabledPetAiVideoProvider
    : IPetAiVideoProvider
{
    public bool IsConfigured => false;

    public Task<PetAiVideoSubmission> SubmitAsync(
        byte[] imageBytes,
        string mimeType,
        string idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        throw new InvalidOperationException(
            "Video provider is disabled.");
    }

    public Task<PetAiVideoProviderResult> GetStatusAsync(
        string providerJobId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        throw new InvalidOperationException(
            "Video provider is disabled.");
    }

    public Task<bool> CancelAsync(
        string providerJobId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        throw new InvalidOperationException(
            "Video provider is disabled.");
    }
}
