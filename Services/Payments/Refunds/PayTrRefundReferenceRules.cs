using System.Text.RegularExpressions;

namespace LoyalAnimal.Server.Services.Payments.Refunds;

public static class PayTrRefundReferenceRules
{
    public static bool IsValid(string? reference)
    {
        return reference != null
            && reference.Length == 35
            && Regex.IsMatch(
                reference,
                @"\ALAR[0-9A-F]{32}\z");
    }
}
