using System.Net;
using System.Net.Sockets;

namespace LoyalAnimal.Server.Services.Payments;

public static class PayTrClientIpValidator
{
    public static bool IsPublicAddress(IPAddress? ip)
    {
        if (ip is null)
            return false;

        if (ip.IsIPv4MappedToIPv6)
            ip = ip.MapToIPv4();

        if (IPAddress.IsLoopback(ip))
            return false;

        var b = ip.GetAddressBytes();

        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            if (b[0] == 0 ||
                b[0] == 10 ||
                b[0] == 127 ||
                b[0] >= 224)
                return false;

            if (b[0] == 100 &&
                b[1] >= 64 && b[1] <= 127)
                return false;

            if (b[0] == 169 && b[1] == 254)
                return false;

            if (b[0] == 172 &&
                b[1] >= 16 && b[1] <= 31)
                return false;

            if (b[0] == 192 &&
                (b[1] == 168 ||
                 (b[1] == 0 && (b[2] == 0 || b[2] == 2)) ||
                 (b[1] == 88 && b[2] == 99)))
                return false;

            if (b[0] == 198 &&
                (b[1] == 18 || b[1] == 19 ||
                 (b[1] == 51 && b[2] == 100)))
                return false;

            if (b[0] == 203 &&
                b[1] == 0 && b[2] == 113)
                return false;

            return true;
        }

        if (ip.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (ip.IsIPv6LinkLocal ||
                ip.IsIPv6Multicast ||
                ip.IsIPv6SiteLocal ||
                ip.IsIPv6Teredo ||
                ip.ScopeId != 0)
                return false;

            if ((b[0] & 0xE0) != 0x20)
                return false;

            if (b[0] == 0x20 &&
                b[1] == 0x01 &&
                b[2] == 0x0D &&
                b[3] == 0xB8)
                return false;

            if (b[0] == 0x20 && b[1] == 0x02)
                return false;

            return true;
        }

        return false;
    }
}
