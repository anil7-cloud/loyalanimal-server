using LoyalAnimal.Server.Data;

namespace LoyalAnimal.Server.Services;

public enum PetAiVideoPreflightStatus
{
    Allowed,
    ExistingRequest,
    InvalidRequest,
    Conflict,
    QuotaExceeded,
    Disabled
}

public sealed record PetAiVideoPreflightResult(
    PetAiVideoPreflightStatus Status,
    long? JobId = null);

public sealed class PetAiVideoCreationPreflight
{
    private readonly AppDbContext _db;
    private readonly PetAiVideoOptions _options;
    private readonly IPetAiVideoProvider _provider;

    public PetAiVideoCreationPreflight(
        AppDbContext db,
        PetAiVideoOptions options,
        IPetAiVideoProvider provider)
    {
        _db = db;
        _options = options;
        _provider = provider;
    }

    public async Task<PetAiVideoPreflightResult> CheckAsync(
        int userId,
        string requestKey,
        byte[] imageBytes,
        string mimeType,
        bool consent,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        if (userId <= 0 ||
            !consent ||
            !PetAiVideoRequestKey.IsValid(requestKey) ||
            !PetAiVideoInputValidator.IsValid(
                imageBytes, mimeType))
        {
            return new(
                PetAiVideoPreflightStatus.InvalidRequest);
        }

        if (!_options.HasRequiredSettings ||
            !_provider.IsConfigured)
        {
            return new(
                PetAiVideoPreflightStatus.Disabled);
        }

        var idempotency =
            new PetAiVideoIdempotencyService(_db);

        var result = await idempotency.CheckAsync(
            userId, requestKey, imageBytes, ct);

        if (result.Status ==
            PetAiVideoRequestStatus.ExistingRequest)
        {
            return new(
                PetAiVideoPreflightStatus.ExistingRequest,
                result.JobId);
        }

        if (result.Status ==
            PetAiVideoRequestStatus.Conflict)
        {
            return new(
                PetAiVideoPreflightStatus.Conflict);
        }

        if (result.Status !=
            PetAiVideoRequestStatus.NewRequest)
        {
            return new(
                PetAiVideoPreflightStatus.InvalidRequest);
        }

        var quota = new PetAiVideoQuotaService(_db);

        if (await quota.CheckAsync(userId, ct) !=
            PetAiVideoQuotaResult.Allowed)
        {
            return new(
                PetAiVideoPreflightStatus.QuotaExceeded);
        }

        return new(
            PetAiVideoPreflightStatus.Allowed);
    }
}
