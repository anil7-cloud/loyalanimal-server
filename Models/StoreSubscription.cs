namespace LoyalAnimal.Server.Models;

public sealed class StoreSubscription
{
    public long Id { get; set; }
    public int UserId { get; set; }
    public string Store { get; set; } = "";
    public string ProductId { get; set; } = "";
    public string TransactionId { get; set; } = "";
    public string OriginalTransactionId { get; set; } = "";
    public string PurchaseTokenHash { get; set; } = "";
    public DateTime PurchasedAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime VerifiedAtUtc { get; set; }
    public bool ProviderVerified { get; set; }
    public bool Revoked { get; set; }
    public bool Refunded { get; set; }
    public bool Sandbox { get; set; }
}
