using System;

namespace LoyalAnimal.Server.Models;

public sealed class PetAiVideoJob
{
    public long Id { get; set; }

    public string? IdempotencyKey { get; set; }

    public string? InputSha256 { get; set; }

    public string? InputStorageKey { get; set; }

    public string? InputMimeType { get; set; }

    public long? InputSizeBytes { get; set; }



    public int OwnerUserId { get; set; }

    public string Status { get; set; } =
        PetAiVideoJobStatus.Pending;

    public string? ProviderJobId { get; set; }

    public string? VideoStorageKey { get; set; }

    public string? ErrorCode { get; set; }

    public int AttemptCount { get; set; }

    public DateTime CreatedAtUtc { get; set; } =
        DateTime.UtcNow;

    public DateTime? StartedAtUtc { get; set; }

    public DateTime? CompletedAtUtc { get; set; }

    public DateTime? ExpiresAtUtc { get; set; }

    public DateTime? LastCheckedAtUtc { get; set; }
}

public static class PetAiVideoJobStatus
{
    public const string Pending = "Pending";

    public const string Processing = "Processing";

    public const string Completed = "Completed";

    public const string Failed = "Failed";

    public const string Cancelled = "Cancelled";

    public const string Expired = "Expired";

    public static bool IsValid(string? status)
    {
        return status is
            Pending or
            Processing or
            Completed or
            Failed or
            Cancelled or
            Expired;
    }

    public static bool IsTerminal(string? status)
    {
        return status is
            Completed or
            Failed or
            Cancelled or
            Expired;
    }

    public static bool CanTransition(
        string current,
        string next)
    {
        return (current, next) switch
        {
            (Pending, Processing) => true,
            (Pending, Cancelled) => true,
            (Pending, Failed) => true,
            (Pending, Expired) => true,

            (Processing, Completed) => true,
            (Processing, Failed) => true,
            (Processing, Cancelled) => true,
            (Processing, Expired) => true,

            (Completed, Expired) => true,

            _ => false
        };
    }
}
