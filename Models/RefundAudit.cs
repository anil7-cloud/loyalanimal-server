namespace LoyalAnimal.Server.Models;

public sealed class RefundAudit
{
    [System.ComponentModel.DataAnnotations.Key]
    [System.ComponentModel.DataAnnotations.Schema.DatabaseGenerated(
        System.ComponentModel.DataAnnotations.Schema.DatabaseGeneratedOption.None)]
    public long RefundId { get; set; }
    public int AdminId { get; set; }
    public bool Approved { get; set; }
    public string Reason { get; set; } = "";
    public DateTime CreatedAtUtc { get; set; }
}
