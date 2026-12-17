using LoyalAnimal.Server.Services.Payments.Transfers;

namespace LoyalAnimal.Server.Models;

public sealed class PayTrSellerTransferRecord
{
    public long Id { get; set; }

    public int ShopId { get; set; }

    public long PaymentId { get; set; }

    public long AmountMinor { get; set; }

    public string Currency { get; set; } = "TRY";

    public string OperationKey { get; set; } = "";

    public string ReferenceNo { get; set; } = "";

    public PayTrTransferStatus Status { get; set; }
        = PayTrTransferStatus.Reserved;

    public bool IsTestMode { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; }
        = DateTime.UtcNow;

    public DateTime? ApprovedAtUtc { get; set; }

    public DateTime? StartedAtUtc { get; set; }

    public DateTime? CompletedAtUtc { get; set; }
}
