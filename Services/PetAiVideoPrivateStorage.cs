using LoyalAnimal.Server.Data;
using Microsoft.EntityFrameworkCore;

namespace LoyalAnimal.Server.Services;

public sealed class PetAiVideoPrivateStorage
{
    private readonly PetAiVideoCloudinaryUploader _uploader;
    private readonly PetAiVideoCloudinaryDownloader _downloader;
    private readonly PetAiVideoCleanupService _cleanup;
    private readonly AppDbContext _db;

    public PetAiVideoPrivateStorage(
        PetAiVideoCloudinaryUploader uploader,
        PetAiVideoCloudinaryDownloader downloader,
        PetAiVideoCleanupService cleanup,
        AppDbContext db)
    {
        _uploader = uploader;
        _downloader = downloader;
        _cleanup = cleanup;
        _db = db;
    }

    public async Task<PetAiVideoStoredInput> UploadAsync(
        int ownerUserId,
        string storageKey,
        byte[] imageBytes,
        string mimeType,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        if (!PetAiVideoCloudinaryUploader.IsOwnedKey(
                ownerUserId, storageKey))
            throw new UnauthorizedAccessException();

        if (!PetAiVideoInputValidator.IsValid(
                imageBytes, mimeType))
            throw new InvalidDataException(
                "Invalid image.");

        return await _uploader.UploadAsync(
            ownerUserId,
            storageKey,
            imageBytes,
            mimeType,
            ct);
    }

    public async Task<byte[]> DownloadAsync(
        int ownerUserId,
        string storageKey,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        if (!PetAiVideoCloudinaryUploader.IsOwnedKey(
                ownerUserId, storageKey))
            throw new UnauthorizedAccessException();

        var owned = await _db.PetAiVideoJobs
            .AsNoTracking()
            .AnyAsync(x =>
                x.OwnerUserId == ownerUserId &&
                x.InputStorageKey == storageKey,
                ct);

        if (!owned)
            throw new UnauthorizedAccessException();

        return await _downloader.DownloadAsync(
            ownerUserId, storageKey, ct);
    }

    public Task QueueDeletionAsync(
        int ownerUserId,
        string storageKey,
        CancellationToken ct = default)
    {
        return _cleanup.QueueInputDeletionAsync(
            ownerUserId, storageKey, ct);
    }
}
