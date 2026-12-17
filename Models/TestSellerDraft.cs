namespace LoyalAnimal.Server.Models;

public sealed class TestSellerDraft
{
    [System.ComponentModel.DataAnnotations.Key]
    public string TransferId { get; set; } = "";
    public long PaymentId { get; set; }
    public int ShopId { get; set; }
    public long SellerMinor { get; set; }
    public long CommissionMinor { get; set; }
    public long WithholdingMinor { get; set; }
    public int AdminId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? VoidedAtUtc { get; set; }
}
