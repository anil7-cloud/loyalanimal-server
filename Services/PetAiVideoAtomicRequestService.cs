using System.Data;
using Microsoft.EntityFrameworkCore;
using LoyalAnimal.Server.Data;
using LoyalAnimal.Server.Models;

namespace LoyalAnimal.Server.Services;

public sealed class PetAiVideoAtomicRequestService
{
    private readonly AppDbContext _db;

    public PetAiVideoAtomicRequestService(
        AppDbContext db)
    {
        _db = db;
    }

    public async Task<long?> CreateAsync(
        int userId,
        string requestKey,
        byte[] imageBytes,
        CancellationToken ct = default)
    {
        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, ct);

        var idempotency =
            new PetAiVideoIdempotencyService(_db);

        var result = await idempotency.CheckAsync(
            userId, requestKey, imageBytes, ct);

        if (result.Status ==
            PetAiVideoRequestStatus.ExistingRequest)
        {
            await transaction.CommitAsync(ct);
            return result.JobId;
        }

        if (result.Status !=
            PetAiVideoRequestStatus.NewRequest)
        {
            return null;
        }

        var quota =
            new PetAiVideoQuotaService(_db);

        if (await quota.CheckAsync(userId, ct) !=
            PetAiVideoQuotaResult.Allowed)
        {
            return null;
        }

        var now = DateTime.UtcNow;

        var job = new PetAiVideoJob
        {
            OwnerUserId = userId,
            IdempotencyKey = requestKey,
            InputSha256 =
                PetAiVideoRequestKey.ComputeImageHash(
                    imageBytes),
            Status = PetAiVideoJobStatus.Pending,
            CreatedAtUtc = now,
            ExpiresAtUtc = now.AddMinutes(20),
            AttemptCount = 0
        };

        _db.PetAiVideoJobs.Add(job);

        await _db.SaveChangesAsync(ct);

        await transaction.CommitAsync(ct);

        return job.Id;
    }

    public async Task<long?> CreateWithStoredInputAsync(
        int userId,
        string requestKey,
        byte[] imageBytes,
        PetAiVideoStoredInput input,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        if (input is null ||
            !PetAiVideoRequestKey.IsValid(requestKey) ||
            !PetAiVideoInputValidator.IsValid(
                imageBytes, input.MimeType))
        {
            return null;
        }

        if (!PetAiVideoCloudinaryUploader.IsOwnedKey(
                userId, input.StorageKey))
        {
            return null;
        }

        var hash =
            PetAiVideoRequestKey.ComputeImageHash(imageBytes);

        if (input.Size != imageBytes.LongLength ||
            !string.Equals(
                input.Sha256, hash,
                StringComparison.Ordinal))
        {
            return null;
        }

        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, ct);

        var idempotency =
            new PetAiVideoIdempotencyService(_db);

        var result = await idempotency.CheckAsync(
            userId, requestKey, imageBytes, ct);

        if (result.Status ==
            PetAiVideoRequestStatus.ExistingRequest)
        {
            var existing = await _db.PetAiVideoJobs
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    x => x.Id == result.JobId &&
                         x.OwnerUserId == userId,
                    ct);

            if (existing is null ||
                existing.InputStorageKey != input.StorageKey ||
                existing.InputMimeType != input.MimeType ||
                existing.InputSizeBytes != input.Size)
            {
                return null;
            }

            await transaction.CommitAsync(ct);

            return existing.Id;
        }

        if (result.Status !=
            PetAiVideoRequestStatus.NewRequest)
        {
            return null;
        }


        var deletionQueued = await _db.CloudinaryDeletionJobs
            .AsNoTracking()
            .AnyAsync(
                x => x.PublicIdPrefix == input.StorageKey,
                ct);

        if (deletionQueued)
            return null;

        var storageAlreadyUsed = await _db.PetAiVideoJobs
            .AsNoTracking()
            .AnyAsync(
                x => x.InputStorageKey == input.StorageKey,
                ct);

        if (storageAlreadyUsed)
            return null;

        var quota = new PetAiVideoQuotaService(_db);

        if (await quota.CheckAsync(userId, ct) !=
            PetAiVideoQuotaResult.Allowed)
        {
            return null;
        }

        var now = DateTime.UtcNow;

        var job = new PetAiVideoJob
        {
            OwnerUserId = userId,
            IdempotencyKey = requestKey,
            InputSha256 = hash,
            InputStorageKey = input.StorageKey,
            InputMimeType = input.MimeType,
            InputSizeBytes = input.Size,
            Status = PetAiVideoJobStatus.Pending,
            CreatedAtUtc = now,
            ExpiresAtUtc = now.AddMinutes(20),
            AttemptCount = 0
        };

        _db.PetAiVideoJobs.Add(job);

        await _db.SaveChangesAsync(ct);

        await transaction.CommitAsync(ct);

        return job.Id;
    }

}
