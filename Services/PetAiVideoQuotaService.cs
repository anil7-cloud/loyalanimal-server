using Microsoft.EntityFrameworkCore;
using LoyalAnimal.Server.Data;
using LoyalAnimal.Server.Models;

namespace LoyalAnimal.Server.Services;

public enum PetAiVideoQuotaResult
{
    Allowed,
    InvalidUser,
    ActiveJobLimit,
    DailyLimit,
    GlobalActiveLimit,
    StorageLimit
}

public sealed class PetAiVideoQuotaService
{
    private readonly AppDbContext _db;

    public PetAiVideoQuotaService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<PetAiVideoQuotaResult> CheckAsync(
        int userId,
        CancellationToken cancellationToken = default)
    {
        if (userId <= 0)
            return PetAiVideoQuotaResult.InvalidUser;

        if (!await _db.Users.AnyAsync(
            x => x.Id == userId,
            cancellationToken))
        {
            return PetAiVideoQuotaResult.InvalidUser;
        }

        var dailyStart = DateTime.UtcNow.AddHours(-24);

        var jobs = _db.PetAiVideoJobs.AsNoTracking();

        var userJobs = jobs.Where(
            x => x.OwnerUserId == userId);

        var activeJobs = jobs.Where(
            x => x.Status == PetAiVideoJobStatus.Pending ||
                 x.Status == PetAiVideoJobStatus.Processing);

        if (await activeJobs.CountAsync(
            x => x.OwnerUserId == userId,
            cancellationToken) >=
            PetAiVideoOptions.MaxActiveJobsPerUser)
        {
            return PetAiVideoQuotaResult.ActiveJobLimit;
        }

        if (await userJobs.CountAsync(
            x => x.CreatedAtUtc >= dailyStart,
            cancellationToken) >=
            PetAiVideoOptions.MaxDailyJobsPerUser)
        {
            return PetAiVideoQuotaResult.DailyLimit;
        }

        if (await activeJobs.CountAsync(
            cancellationToken) >=
            PetAiVideoOptions.MaxGlobalActiveJobs)
        {
            return PetAiVideoQuotaResult.GlobalActiveLimit;
        }

        if (await userJobs.CountAsync(
            cancellationToken) >=
            PetAiVideoOptions.MaxStoredJobsPerUser)
        {
            return PetAiVideoQuotaResult.StorageLimit;
        }

        return PetAiVideoQuotaResult.Allowed;
    }
}
