using System.Data;
using Microsoft.EntityFrameworkCore;
using LoyalAnimal.Server.Data;
using LoyalAnimal.Server.Models;

namespace LoyalAnimal.Server.Services;

public sealed record PetAiVideoJobCreationResult(
    PetAiVideoQuotaResult QuotaResult,
    long? JobId);

public sealed class PetAiVideoJobService
{
    private readonly AppDbContext _db;

    private readonly PetAiVideoQuotaService _quota;

    public PetAiVideoJobService(
        AppDbContext db,
        PetAiVideoQuotaService quota)
    {
        _db = db;
        _quota = quota;
    }

    public async Task<PetAiVideoJobCreationResult>
        CreateAsync(
            int userId,
            CancellationToken cancellationToken = default)
    {
        if (userId <= 0)
        {
            return new(
                PetAiVideoQuotaResult.InvalidUser,
                null);
        }

        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        var quotaResult = await _quota.CheckAsync(
            userId,
            cancellationToken);

        if (quotaResult !=
            PetAiVideoQuotaResult.Allowed)
        {
            await transaction.RollbackAsync(
                cancellationToken);

            return new(quotaResult, null);
        }

        var now = DateTime.UtcNow;

        var job = new PetAiVideoJob
        {
            OwnerUserId = userId,

            Status = PetAiVideoJobStatus.Pending,

            CreatedAtUtc = now,

            ExpiresAtUtc = now.Add(
                PetAiVideoOptions.MaxJobDuration),

            AttemptCount = 0
        };

        _db.PetAiVideoJobs.Add(job);

        await _db.SaveChangesAsync(
            cancellationToken);

        await transaction.CommitAsync(
            cancellationToken);

        return new(
            PetAiVideoQuotaResult.Allowed,
            job.Id);
    }

    public async Task<PetAiVideoJob?> GetOwnedJobAsync(
        int userId,
        long jobId,
        CancellationToken cancellationToken = default)
    {
        if (userId <= 0 || jobId <= 0)
            return null;

        return await _db.PetAiVideoJobs
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == jobId &&
                     x.OwnerUserId == userId,
                cancellationToken);
    }
}
