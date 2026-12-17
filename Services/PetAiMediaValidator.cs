using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using LoyalAnimal.Server.Models;

namespace LoyalAnimal.Server.Services;

public static class PetAiMediaValidator
{
    public const int MaxImageBytes = 5 * 1024 * 1024;

    public const int MaxAudioBytes = 10 * 1024 * 1024;

    public static int GetMaximumBytes(string type)
    {
        if (PetAiAnalysisTypes.IsImageAnalysis(type))
            return MaxImageBytes;

        if (PetAiAnalysisTypes.IsAudioAnalysis(type))
            return MaxAudioBytes;

        throw new ArgumentOutOfRangeException(nameof(type));
    }

    public static string? DetectImageMime(
        ReadOnlySpan<byte> data)
    {
        if (data.Length < 12 ||
            data.Length > MaxImageBytes)
            return null;

        if (data[0] == 0xFF &&
            data[1] == 0xD8 &&
            data[2] == 0xFF &&
            data[^2] == 0xFF &&
            data[^1] == 0xD9)
            return "image/jpeg";

        if (data.StartsWith(
            new byte[]
            {
                0x89, 0x50, 0x4E, 0x47,
                0x0D, 0x0A, 0x1A, 0x0A
            }))
            return "image/png";

        if (data[..4].SequenceEqual("RIFF"u8) &&
            data.Slice(8, 4).SequenceEqual("WEBP"u8))
            return "image/webp";

        return null;
    }

    public static string? DetectAudioMime(
        ReadOnlySpan<byte> data)
    {
        if (data.Length < 44 ||
            data.Length > MaxAudioBytes)
            return null;

        if (data[..4].SequenceEqual("RIFF"u8) &&
            data.Slice(8, 4).SequenceEqual("WAVE"u8))
            return "audio/wav";

        if (data[..4].SequenceEqual("fLaC"u8))
            return "audio/flac";

        if (data[..3].SequenceEqual("ID3"u8))
            return "audio/mpeg";

        if (data[0] == 0xFF &&
            (data[1] & 0xE0) == 0xE0 &&
            (data[1] & 0x18) != 0x08 &&
            (data[1] & 0x06) == 0x02 &&
            (data[2] & 0xF0) != 0xF0 &&
            (data[2] & 0xF0) != 0x00 &&
            (data[2] & 0x0C) != 0x0C)
            return "audio/mpeg";

        return null;
    }

    public static string? Validate(
        string type,
        byte[]? data)
    {
        if (data is null || data.Length == 0)
            return null;

        if (PetAiAnalysisTypes.IsImageAnalysis(type))
            return DetectImageMime(data);

        if (PetAiAnalysisTypes.IsAudioAnalysis(type))
            return DetectAudioMime(data);

        return null;
    }

    public static async Task<byte[]> ReadBoundedAsync(
        Stream stream,
        string type,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);

        var maximum = GetMaximumBytes(type);

        if (stream.CanSeek &&
            stream.Length - stream.Position > maximum)
            throw new InvalidDataException(
                "Medya dosyasi cok buyuk.");

        using var memory = new MemoryStream();

        var buffer = new byte[81920];

        try
        {
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var read = await stream.ReadAsync(
                    buffer.AsMemory(),
                    cancellationToken);

                if (read == 0)
                    break;

                if (memory.Length + read > maximum)
                    throw new InvalidDataException(
                        "Medya dosyasi cok buyuk.");

                await memory.WriteAsync(
                    buffer.AsMemory(0, read),
                    cancellationToken);
            }

            if (memory.Length == 0)
                throw new InvalidDataException(
                    "Medya dosyasi bos.");

            return memory.ToArray();
        }
        finally
        {
            Array.Clear(buffer, 0, buffer.Length);

            if (memory.TryGetBuffer(out var segment) &&
                segment.Array is not null)
            {
                Array.Clear(
                    segment.Array,
                    segment.Offset,
                    segment.Count);
            }
        }
    }
}
