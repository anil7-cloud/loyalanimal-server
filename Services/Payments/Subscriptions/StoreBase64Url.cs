namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public static class StoreBase64Url
{
    public static byte[] Decode(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);

        if (value.Length > 65536)
            throw new FormatException("Encoded value too large.");

        if (value.Any(c =>
            !char.IsAsciiLetterOrDigit(c) &&
            c != '-' &&
            c != '_'))
        {
            throw new FormatException(
                "Invalid Base64Url character.");
        }

        if (value.Length % 4 == 1)
            throw new FormatException(
                "Invalid Base64Url length.");

        var normalized = value
            .Replace('-', '+')
            .Replace('_', '/');

        normalized = normalized.PadRight(
            (normalized.Length + 3) / 4 * 4, '=');

        var bytes = Convert.FromBase64String(normalized);

        if (Encode(bytes) != value)
            throw new FormatException(
                "Noncanonical Base64Url.");

        return bytes;
    }

    public static string Encode(byte[] value)
    {
        return Convert.ToBase64String(value)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }
}
