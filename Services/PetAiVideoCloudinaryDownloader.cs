using CloudinaryDotNet;
using System.Net.Http;

namespace LoyalAnimal.Server.Services;

public sealed class PetAiVideoCloudinaryDownloader
{
    private readonly Cloudinary _cloudinary;

    public PetAiVideoCloudinaryDownloader(
        Cloudinary cloudinary)
    {
        _cloudinary = cloudinary;
    }

    public async Task<byte[]> DownloadAsync(
        int ownerUserId,
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!PetAiVideoCloudinaryUploader.IsOwnedKey(
                ownerUserId, storageKey))
            throw new UnauthorizedAccessException();

        var transformation = new Transformation()
            .Width(1600)
            .Height(1600)
            .Crop("limit")
            .FetchFormat("jpg");

        var signedUrl = _cloudinary.Api.UrlImgUp
            .Type("authenticated")
            .Secure(true)
            .Signed(true)
            .Transform(transformation)
            .BuildUrl(storageKey + ".jpg");

        if (!Uri.TryCreate(
                signedUrl, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || !string.Equals(
                uri.Host,
                "res.cloudinary.com",
                StringComparison.OrdinalIgnoreCase)
            || !uri.IsDefaultPort
            || !string.IsNullOrEmpty(uri.UserInfo))
        {
            throw new InvalidDataException(
                "Invalid storage address.");
        }

        const int maxBytes = 5 * 1024 * 1024;

        using var timeout =
            CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken);

        timeout.CancelAfter(TimeSpan.FromSeconds(20));

        using var handler = new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false
        };

        using var client = new HttpClient(handler);

        using var response = await client.GetAsync(
            uri,
            HttpCompletionOption.ResponseHeadersRead,
            timeout.Token);

        response.EnsureSuccessStatusCode();

        if (response.Content.Headers.ContentLength > maxBytes)
            throw new InvalidDataException(
                "Image too large.");

        if (!string.Equals(
                response.Content.Headers.ContentType?.MediaType,
                "image/jpeg",
                StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException(
                "Invalid image format.");

        await using var stream =
            await response.Content.ReadAsStreamAsync(
                timeout.Token);

        using var output = new MemoryStream();

        var buffer = new byte[81920];

        try
        {
            while (true)
            {
                var read = await stream.ReadAsync(
                    buffer.AsMemory(),
                    timeout.Token);

                if (read == 0)
                    break;

                if (output.Length + read > maxBytes)
                    throw new InvalidDataException(
                        "Image too large.");

                await output.WriteAsync(
                    buffer.AsMemory(0, read),
                    timeout.Token);
            }

            var bytes = output.ToArray();

            if (!PetAiVideoInputValidator.IsValid(
                    bytes, "image/jpeg"))
            {
                System.Security.Cryptography
                    .CryptographicOperations.ZeroMemory(bytes);

                throw new InvalidDataException(
                    "Invalid image content.");
            }

            return bytes;
        }
        finally
        {
            System.Security.Cryptography
                .CryptographicOperations.ZeroMemory(buffer);

            if (output.TryGetBuffer(out var segment))
            {
                System.Security.Cryptography
                    .CryptographicOperations.ZeroMemory(
                        segment.AsSpan());
            }
        }
    }
}
