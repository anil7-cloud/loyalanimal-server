using LoyalAnimal.Server.Data;
using LoyalAnimal.Server.Models;
using Microsoft.EntityFrameworkCore;

namespace LoyalAnimal.Server.Services;

public sealed class PetAiVideoCleanupService
{
    private readonly AppDbContext _db;

    public PetAiVideoCleanupService(AppDbContext db)
    {
        _db = db;
    }

    public async Task QueueInputDeletionAsync(
        int ownerUserId,
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!PetAiVideoCloudinaryUploader.IsOwnedKey(
                ownerUserId, storageKey))
        {
            throw new UnauthorizedAccessException(
                "Invalid storage ownership.");
        }

        var exists = await _db.CloudinaryDeletionJobs
            .AnyAsync(
                x => x.PublicIdPrefix == storageKey,
                cancellationToken);

        if (exists)
            return;

        var now = DateTime.UtcNow;

        _db.CloudinaryDeletionJobs.Add(
            new CloudinaryDeletionJob
            {
                PublicIdPrefix = storageKey,
                CreatedAtUtc = now,
                NextAttemptAtUtc = now
            });

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> QueueUnattachedInputDeletionAsync(
        int ownerUserId,
        string storageKey,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        if (!PetAiVideoCloudinaryUploader.IsOwnedKey(
                ownerUserId, storageKey))
        {
            throw new UnauthorizedAccessException();
        }

        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable, ct);

        var attached = await _db.PetAiVideoJobs
            .AsNoTracking()
            .AnyAsync(
                x => x.InputStorageKey == storageKey,
                ct);

        if (attached)
            return false;

        await QueueInputDeletionAsync(
            ownerUserId, storageKey, ct);

        await transaction.CommitAsync(ct);

        return true;
    }

}
