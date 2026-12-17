namespace LoyalAnimal.Server.Services;

public sealed record PetAiVideoStoredInput(
    string StorageKey,
    string MimeType,
    long Size,
    string Sha256);

public interface IPetAiVideoStorage
{
    bool IsConfigured { get; }

    Task<PetAiVideoStoredInput> SaveInputAsync(
        int ownerUserId,
        byte[] imageBytes,
        string mimeType,
        CancellationToken cancellationToken = default);

    Task<Stream> OpenInputAsync(
        int ownerUserId,
        string storageKey,
        CancellationToken cancellationToken = default);

    Task DeleteInputAsync(
        int ownerUserId,
        string storageKey,
        CancellationToken cancellationToken = default);
}
