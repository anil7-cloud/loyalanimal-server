namespace LoyalAnimal.Server.Models;

public static class PaymentCheckoutStatus
{
    public const string NotStarted = "NotStarted";
    public const string Processing = "Processing";
    public const string TokenIssued = "TokenIssued";
    public const string Failed = "Failed";
    public const string Unknown = "Unknown";

    public static bool IsValid(string? status)
    {
        return status is
            NotStarted or
            Processing or
            TokenIssued or
            Failed or
            Unknown;
    }

    public static bool CanTransition(
        string current,
        string next)
    {
        return (current, next) switch
        {
            (NotStarted, Processing) => true,
            (Processing, TokenIssued) => true,
            (Processing, Failed) => true,
            (Processing, Unknown) => true,
            (Unknown, TokenIssued) => true,
            (Unknown, Failed) => true,
            _ => false
        };
    }
}
