using System.Security.Cryptography;
using System.Text;

namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public sealed class StoreReferenceProtection
{
    private readonly byte[] key;

    public StoreReferenceProtection(byte[] encryptionKey)
    {
        ArgumentNullException.ThrowIfNull(encryptionKey);

        if (encryptionKey.Length != 32)
            throw new ArgumentException(
                "A 256-bit key is required.");

        key = encryptionKey.ToArray();
    }

    private static byte[] Context(
        int userId,
        string store,
        string transactionId)
    {
        if (userId <= 0 ||
            !StoreSubscriptionRules.IsSupportedStore(store) ||
            !StoreSubscriptionRules.IsValidTransaction(transactionId))
            throw new ArgumentException(
                "Invalid reference context.");

        return Encoding.UTF8.GetBytes(
            FormattableString.Invariant(
                $"loyalanimal:v1:{userId}:{store}:{transactionId}"));
    }

    public string Protect(
        int userId,
        string store,
        string transactionId,
        string reference)
    {
        if (!StorePurchaseSecurity.IsValidReference(reference))
            throw new ArgumentException(
                "Invalid purchase reference.");

        var context = Context(
            userId, store, transactionId);

        var nonce = RandomNumberGenerator.GetBytes(12);
        var plaintext = Encoding.UTF8.GetBytes(reference);
        var ciphertext = new byte[plaintext.Length];
        var tag = new byte[16];

        try
        {
            using var aes = new AesGcm(key, 16);

            aes.Encrypt(
                nonce,
                plaintext,
                ciphertext,
                tag,
                context);

            var output = new byte[
                1 + nonce.Length +
                tag.Length + ciphertext.Length];

            output[0] = 1;

            nonce.CopyTo(output, 1);
            tag.CopyTo(output, 13);
            ciphertext.CopyTo(output, 29);

            return Convert.ToBase64String(output);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    public string? Unprotect(
        int userId,
        string store,
        string transactionId,
        string? protectedReference)
    {
        if (string.IsNullOrWhiteSpace(protectedReference) ||
            protectedReference.Length > 22000)
            return null;

        byte[]? plaintext = null;

        try
        {
            var context = Context(
                userId, store, transactionId);

            var data = Convert.FromBase64String(
                protectedReference);

            if (data.Length <= 29 || data[0] != 1)
                return null;

            plaintext = new byte[data.Length - 29];

            using var aes = new AesGcm(key, 16);

            aes.Decrypt(
                data.AsSpan(1, 12),
                data.AsSpan(29),
                data.AsSpan(13, 16),
                plaintext,
                context);

            var reference =
                new UTF8Encoding(false, true)
                    .GetString(plaintext);

            return StorePurchaseSecurity
                .IsValidReference(reference)
                    ? reference
                    : null;
        }
        catch (Exception ex) when (
            ex is CryptographicException ||
            ex is FormatException ||
            ex is ArgumentException)
        {
            return null;
        }
        finally
        {
            if (plaintext is not null)
                CryptographicOperations
                    .ZeroMemory(plaintext);
        }
    }
}
