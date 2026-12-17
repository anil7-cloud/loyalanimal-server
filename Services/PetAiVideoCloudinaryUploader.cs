using CloudinaryDotNet;
using CloudinaryDotNet.Actions;

namespace LoyalAnimal.Server.Services;

public sealed class PetAiVideoCloudinaryUploader
{
    private readonly Cloudinary _cloudinary;

    public PetAiVideoCloudinaryUploader(
        Cloudinary cloudinary)
    {
        _cloudinary = cloudinary;
    }

    public static string CreateStorageKey(int ownerUserId)
    {
        if (ownerUserId <= 0)
            throw new ArgumentOutOfRangeException(
                nameof(ownerUserId));

        return
            $"loyalanimal/pet-ai-videos/{ownerUserId}/{Guid.NewGuid():N}";
    }

    public async Task<PetAiVideoStoredInput> UploadAsync(
        int ownerUserId,
        string storageKey,
        byte[] imageBytes,
        string mimeType,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        if (!PetAiVideoInputValidator.IsValid(
            imageBytes, mimeType))
        {
            throw new InvalidDataException(
                "Invalid video input image.");
        }

        if (!IsOwnedKey(ownerUserId, storageKey))
        {
            throw new InvalidDataException(
                "Invalid storage key.");
        }

        var extension = mimeType switch
        {
            "image/jpeg" => "jpg",
            "image/png" => "png",
            "image/webp" => "webp",
            _ => throw new InvalidDataException()
        };

        var folder =
            $"loyalanimal/pet-ai-videos/{ownerUserId}";

        var publicId = storageKey[(folder.Length + 1)..];

        using var stream =
            new MemoryStream(imageBytes, writable: false);

        var parameters = new ImageUploadParams
        {
            File = new FileDescription(
                $"input.{extension}", stream),
            Folder = folder,
            PublicId = publicId,
            Type = "authenticated",
            Overwrite = false
        };

        var result =
            await _cloudinary.UploadAsync(parameters);

        if (result is null ||
            result.Error is not null ||
            result.PublicId != storageKey)
        {
            throw new InvalidOperationException(
                "Private image upload failed.");
        }

        return new PetAiVideoStoredInput(
            storageKey,
            mimeType,
            imageBytes.LongLength,
            PetAiVideoRequestKey.ComputeImageHash(
                imageBytes));
    }

    public static bool IsOwnedKey(
        int ownerUserId,
        string? storageKey)
    {
        if (ownerUserId <= 0 ||
            string.IsNullOrWhiteSpace(storageKey))
        {
            return false;
        }

        var prefix =
            $"loyalanimal/pet-ai-videos/{ownerUserId}/";

        if (!storageKey.StartsWith(
            prefix, StringComparison.Ordinal))
        {
            return false;
        }

        var identifier = storageKey[prefix.Length..];

        return identifier.Length == 32 &&
            Guid.TryParseExact(identifier, "N", out _);
    }
}
