using Microsoft.EntityFrameworkCore;
using LoyalAnimal.Server.Data;

namespace LoyalAnimal.Server.Services;

public enum PetAiVideoRequestStatus
{
    NewRequest,
    ExistingRequest,
    Conflict,
    InvalidRequest
}

public sealed record PetAiVideoRequestResult(
    PetAiVideoRequestStatus Status,
    long? JobId = null);

public sealed class PetAiVideoIdempotencyService
{
    private readonly AppDbContext _db;

    public PetAiVideoIdempotencyService(
        AppDbContext db)
    {
        _db = db;
    }

    public async Task<PetAiVideoRequestResult> CheckAsync(
        int userId,
        string? requestKey,
        byte[] imageBytes,
        CancellationToken cancellationToken = default)
    {
        if (userId <= 0 ||
            !PetAiVideoRequestKey.IsValid(requestKey) ||
            imageBytes is null ||
            imageBytes.Length == 0 ||
            imageBytes.Length >
                PetAiVideoOptions.MaxInputBytes)
        {
            return new(
                PetAiVideoRequestStatus.InvalidRequest);
        }

        var userExists = await _db.Users
            .AnyAsync(
                x => x.Id == userId,
                cancellationToken);

        if (!userExists)
        {
            return new(
                PetAiVideoRequestStatus.InvalidRequest);
        }

        var hash =
            PetAiVideoRequestKey.ComputeImageHash(
                imageBytes);

        var existing = await _db.PetAiVideoJobs
            .AsNoTracking()
            .Where(x =>
                x.OwnerUserId == userId &&
                x.IdempotencyKey == requestKey)
            .Select(x => new
            {
                x.Id,
                x.InputSha256
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (existing is null)
        {
            return new(
                PetAiVideoRequestStatus.NewRequest);
        }

        if (!string.Equals(
            existing.InputSha256,
            hash,
            StringComparison.Ordinal))
        {
            return new(
                PetAiVideoRequestStatus.Conflict);
        }

        return new(
            PetAiVideoRequestStatus.ExistingRequest,
            existing.Id);
    }
}
