using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace LoyalAnimal.Server.Services;

public static class PetAiVideoRequestKey
{
    public static bool IsValid(string? key)
    {
        return key is not null &&
            key.Length >= 16 &&
            key.Length <= 64 &&
            Regex.IsMatch(
                key,
                @"\A[a-zA-Z0-9_-]+\z");
    }

    public static string ComputeImageHash(
        byte[] imageBytes)
    {
        ArgumentNullException.ThrowIfNull(imageBytes);

        if (imageBytes.Length == 0 ||
            imageBytes.Length >
                PetAiVideoOptions.MaxInputBytes)
        {
            throw new ArgumentException(
                "Invalid image size.");
        }

        return Convert.ToHexString(
            SHA256.HashData(imageBytes));
    }
}
