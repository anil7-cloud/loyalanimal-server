using Microsoft.EntityFrameworkCore;
using LoyalAnimal.Server.Data;
using LoyalAnimal.Server.Models;

namespace LoyalAnimal.Server.Services;

public enum PetAiVideoCancelResult
{
    Cancelled,
    NotFound,
    InvalidState
}

public sealed class PetAiVideoStateService
{
    private readonly AppDbContext _db;

    public PetAiVideoStateService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<PetAiVideoCancelResult>
        CancelPendingAsync(
            int userId,
            long jobId,
            CancellationToken cancellationToken = default)
    {
        if (userId <= 0 || jobId <= 0)
            return PetAiVideoCancelResult.NotFound;

        var now = DateTime.UtcNow;

        var updated = await _db.PetAiVideoJobs
            .Where(x =>
                x.Id == jobId &&
                x.OwnerUserId == userId &&
                x.Status == PetAiVideoJobStatus.Pending &&
                x.ProviderJobId == null)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(
                        x => x.Status,
                        PetAiVideoJobStatus.Cancelled)
                    .SetProperty(
                        x => x.CompletedAtUtc,
                        (DateTime?)now),
                cancellationToken);

        if (updated == 1)
            return PetAiVideoCancelResult.Cancelled;

        var exists = await _db.PetAiVideoJobs
            .AsNoTracking()
            .AnyAsync(
                x => x.Id == jobId &&
                     x.OwnerUserId == userId,
                cancellationToken);

        return exists
            ? PetAiVideoCancelResult.InvalidState
            : PetAiVideoCancelResult.NotFound;
    }

    public async Task<int> ExpirePendingAsync(
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;

        return await _db.PetAiVideoJobs
            .Where(x =>
                x.Status == PetAiVideoJobStatus.Pending &&
                x.ProviderJobId == null &&
                x.ExpiresAtUtc != null &&
                x.ExpiresAtUtc <= now)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(
                        x => x.Status,
                        PetAiVideoJobStatus.Expired)
                    .SetProperty(
                        x => x.CompletedAtUtc,
                        (DateTime?)now),
                cancellationToken);
    }
}
