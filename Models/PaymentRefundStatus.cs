namespace LoyalAnimal.Server.Models;

public static class PaymentRefundStatus
{
    public const string Requested = "Requested";
    public const string Approved = "Approved";
    public const string Processing = "Processing";
    public const string Succeeded = "Succeeded";
    public const string Rejected = "Rejected";
    public const string Unknown = "Unknown";
    public const string Failed = "Failed";

    public static bool CanTransition(
        string current,
        string next)
    {
        return (current, next) switch
        {
            (Requested, Approved) => true,
            (Requested, Rejected) => true,
            (Approved, Processing) => true,
            (Approved, Rejected) => true,
            (Processing, Succeeded) => true,
            (Processing, Failed) => true,
            (Processing, Unknown) => true,
            (Unknown, Succeeded) => true,
            (Unknown, Failed) => true,
            _ => false
        };
    }
}
