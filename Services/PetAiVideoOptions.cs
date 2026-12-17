
using System;

namespace LoyalAnimal.Server.Services;

public sealed class PetAiVideoOptions
{
    public const int MaxInputBytes =
        5 * 1024 * 1024;

    public const int MaxVideoBytes =
        50 * 1024 * 1024;

    public const int MaxActiveJobsPerUser = 1;

    public const int MaxDailyJobsPerUser = 3;

    public const int MaxGlobalActiveJobs = 4;

    public const int MaxStoredJobsPerUser = 100;

    public static readonly TimeSpan RequestTimeout =
        TimeSpan.FromSeconds(60);

    public static readonly TimeSpan PollInterval =
        TimeSpan.FromSeconds(15);

    public static readonly TimeSpan MaxJobDuration =
        TimeSpan.FromMinutes(20);

    public static readonly TimeSpan VideoRetention =
        TimeSpan.FromDays(7);

    public bool Enabled { get; } =
        string.Equals(
            Environment.GetEnvironmentVariable(
                "PET_AI_VIDEO_ENABLED"),
            "true",
            StringComparison.OrdinalIgnoreCase);

    public string Provider { get; } =
        Environment.GetEnvironmentVariable(
            "PET_AI_VIDEO_PROVIDER")?.Trim() ?? "";

    public string ApiKey { get; } =
        Environment.GetEnvironmentVariable(
            "PET_AI_VIDEO_API_KEY")?.Trim() ?? "";

    public string Model { get; } =
        Environment.GetEnvironmentVariable(
            "PET_AI_VIDEO_MODEL")?.Trim() ?? "";

    public bool HasRequiredSettings =>
        Enabled &&
        !string.IsNullOrWhiteSpace(Provider) &&
        !string.IsNullOrWhiteSpace(ApiKey) &&
        !string.IsNullOrWhiteSpace(Model);
}
