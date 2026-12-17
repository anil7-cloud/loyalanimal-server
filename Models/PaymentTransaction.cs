namespace LoyalAnimal.Server.Models;

public sealed class PaymentTransaction
{
    public long Id { get; set; }

    // PAYTR CHECKOUT STATE

    public string CheckoutStatus { get; set; } =
        PaymentCheckoutStatus.NotStarted;

    public DateTime? CheckoutStartedAtUtc { get; set; }

    public DateTime? CheckoutCompletedAtUtc { get; set; }

    public string? CheckoutAttemptId { get; set; }



    public int BuyerUserId { get; set; }

    public string MerchantOid { get; set; } = "";

    public string Provider { get; set; } = "PayTR";

    public string Purpose { get; set; } = "";

    public long ReferenceId { get; set; }

    public long AmountMinor { get; set; }

    public long? ReceivedAmountMinor { get; set; }

    public string Currency { get; set; } = "TRY";

    public string Status { get; set; } =
        PaymentTransactionStatus.Pending;

    public bool IsTestMode { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; } =
        DateTime.UtcNow;

    public DateTime? PaidAtUtc { get; set; }

    public DateTime? FailedAtUtc { get; set; }

    public DateTime? RefundedAtUtc { get; set; }

    public DateTime? LastCallbackAtUtc { get; set; }
}

public static class PaymentTransactionStatus
{
    public const string Pending = "Pending";
    public const string Paid = "Paid";
    public const string Failed = "Failed";
    public const string RefundPending = "RefundPending";
    public const string PartiallyRefunded = "PartiallyRefunded";
    public const string Refunded = "Refunded";
    public const string ReviewRequired = "ReviewRequired";

    public static bool IsValid(string? status) =>
        status is Pending or Paid or Failed
            or RefundPending or PartiallyRefunded
            or Refunded or ReviewRequired;
}

public static class PaymentPurpose
{
    public const string PetShopOrder = "PetShopOrder";

    public const string PetSitterBooking =
        "PetSitterBooking";

    public const string PetWalkBooking =
        "PetWalkBooking";

    public static bool IsValid(string? purpose) =>
        purpose is PetShopOrder
            or PetSitterBooking
            or PetWalkBooking;
}
