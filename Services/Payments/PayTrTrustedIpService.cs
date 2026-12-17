using System.Net;
using Microsoft.AspNetCore.Http;

namespace LoyalAnimal.Server.Services.Payments;

public static class PayTrTrustedIpService
{
    private static IPAddress Normalize(IPAddress ip)
    {
        return ip.IsIPv4MappedToIPv6
            ? ip.MapToIPv4()
            : ip;
    }

    public static IPAddress? Resolve(HttpContext http)
    {
        var configured = Environment.GetEnvironmentVariable(
            "PAYTR_TRUSTED_PROXY_IPS");

        if (string.IsNullOrWhiteSpace(configured))
            return null;

        var trusted = new HashSet<IPAddress>();

        foreach (var value in configured.Split(','))
        {
            if (!IPAddress.TryParse(value.Trim(), out var ip))
                return null;

            trusted.Add(Normalize(ip));
        }

        if (trusted.Count == 0 || trusted.Count > 32)
            return null;

        var remote = http.Connection.RemoteIpAddress;

        if (remote is null ||
            !trusted.Contains(Normalize(remote)))
            return null;

        var forwarded = http.Request.Headers[
            "X-Forwarded-For"].ToString();

        if (string.IsNullOrWhiteSpace(forwarded) ||
            forwarded.Length > 2048)
            return null;

        var entries = forwarded.Split(',');

        if (entries.Length > 16)
            return null;

        for (int i = entries.Length - 1; i >= 0; i--)
        {
            if (!IPAddress.TryParse(
                entries[i].Trim(), out var parsed))
                return null;

            var candidate = Normalize(parsed);

            if (trusted.Contains(candidate))
                continue;

            return PayTrClientIpValidator
                .IsPublicAddress(candidate)
                    ? candidate
                    : null;
        }

        return null;
    }
}
