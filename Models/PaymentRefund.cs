namespace LoyalAnimal.Server.Models;

public sealed class PaymentRefund
{
    public long Id { get; set; }

    public long PaymentId { get; set; }

    public int RequestedByUserId { get; set; }

    public long AmountMinor { get; set; }

    public string Currency { get; set; } = "TRY";

    public string ReferenceNo { get; set; } = "";

    public string Status { get; set; } = "Requested";

    public string Reason { get; set; } = "";

    public bool IsTestMode { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; }
        = DateTime.UtcNow;

    public DateTime? StartedAtUtc { get; set; }

    public DateTime? CompletedAtUtc { get; set; }
}
