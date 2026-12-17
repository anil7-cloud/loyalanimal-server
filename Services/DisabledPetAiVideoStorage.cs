namespace LoyalAnimal.Server.Services;

public sealed class DisabledPetAiVideoStorage
    : IPetAiVideoStorage
{
    public bool IsConfigured => false;

    public Task<PetAiVideoStoredInput> SaveInputAsync(
        int ownerUserId,
        byte[] imageBytes,
        string mimeType,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        throw new InvalidOperationException(
            "Video storage is not configured.");
    }

    public Task<Stream> OpenInputAsync(
        int ownerUserId,
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        throw new InvalidOperationException(
            "Video storage is not configured.");
    }

    public Task DeleteInputAsync(
        int ownerUserId,
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        throw new InvalidOperationException(
            "Video storage is not configured.");
    }
}
