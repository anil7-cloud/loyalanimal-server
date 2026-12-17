using System.Net;
using System.Net.Mail;

namespace LoyalAnimal.Server.Services.Payments;

public static class PayTrCustomerValidator
{
    public static bool IsValid(PayTrCustomer? customer)
    {
        if (customer is null)
            return false;

        if (!IsValidEmail(customer.Email))
            return false;

        if (!IsValidText(customer.Name, 60))
            return false;

        if (!IsValidText(customer.Address, 400))
            return false;

        if (!IsValidText(customer.Phone, 20))
            return false;

        if (!IsValidPhone(customer.Phone))
            return false;

        if (!IPAddress.TryParse(
            customer.IpAddress, out var ip))
            return false;

        if (IPAddress.IsLoopback(ip) ||
            ip.Equals(IPAddress.Any) ||
            ip.Equals(IPAddress.IPv6Any))
            return false;

        return true;
    }

    private static bool IsValidText(
        string? value, int maxLength)
    {
        return !string.IsNullOrWhiteSpace(value) &&
            value.Length <= maxLength &&
            !value.Any(char.IsControl);
    }

    private static bool IsValidEmail(string? email)
    {
        if (!IsValidText(email, 100))
            return false;

        if (email!.Any(c => c > 127))
            return false;

        return MailAddress.TryCreate(
            email, out var address) &&
            address.Address == email;
    }

    private static bool IsValidPhone(string phone)
    {
        if (phone.Any(c =>
            !(c >= '0' && c <= '9') &&
            c != '+' &&
            c != ' ' &&
            c != '-' &&
            c != '(' &&
            c != ')'))
            return false;

        var digits = phone.Count(
            c => c >= '0' && c <= '9');

        return digits >= 7 && digits <= 15;
    }
}
