using System;
using System.Text.RegularExpressions;

namespace LoyalAnimal.Server.Services;

public sealed class PetAiImageOptions
{
    public const int MaxInputBytes =
        5 * 1024 * 1024;

    public const int MaxOutputBytes =
        10 * 1024 * 1024;

    public const int MaxProviderResponseBytes =
        16 * 1024 * 1024;

    public static readonly TimeSpan RequestTimeout =
        TimeSpan.FromSeconds(120);

    public string ApiKey { get; }

    public string Model { get; }

    public bool Enabled { get; }

    public PetAiImageOptions()
    {
        ApiKey = (
            Environment.GetEnvironmentVariable(
                "PET_AI_IMAGE_API_KEY") ?? ""
        ).Trim();

        Model = (
            Environment.GetEnvironmentVariable(
                "PET_AI_IMAGE_MODEL") ?? ""
        ).Trim();

        Enabled = string.Equals(
            Environment.GetEnvironmentVariable(
                "PET_AI_IMAGE_ENABLED"),
            "true",
            StringComparison.OrdinalIgnoreCase);
    }

    public bool IsConfigured =>
        Enabled &&
        !string.IsNullOrWhiteSpace(ApiKey) &&
        IsValidModel(Model);

    public static bool IsValidModel(string? model)
    {
        return !string.IsNullOrWhiteSpace(model) &&
            model.Length <= 100 &&
            Regex.IsMatch(
                model,
                @"\A[a-zA-Z0-9][a-zA-Z0-9._-]*\z");
    }

    public Uri GetEndpoint()
    {
        if (!IsConfigured)
            throw new InvalidOperationException(
                "Image generation is not configured.");

        return new Uri(
            "https://generativelanguage.googleapis.com/" +
            "v1beta/models/" +
            Model +
            ":generateContent");
    }
}
