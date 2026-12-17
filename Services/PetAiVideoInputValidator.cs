namespace LoyalAnimal.Server.Services;

public static class PetAiVideoInputValidator
{
    public static bool IsValid(
        byte[]? bytes,
        string? mimeType)
    {
        if (bytes is null ||
            bytes.Length < 12 ||
            bytes.Length >
                PetAiVideoOptions.MaxInputBytes)
        {
            return false;
        }

        if (mimeType is not
            ("image/jpeg" or
             "image/png" or
             "image/webp"))
        {
            return false;
        }

        return PetAiImageService.MatchesImage(
            bytes, mimeType);
    }
}
