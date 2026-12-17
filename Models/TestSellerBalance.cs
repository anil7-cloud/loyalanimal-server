namespace LoyalAnimal.Server.Models;

// An immutable balance snapshot for one seller after an approved test refund.
public sealed class TestSellerBalance
{
    public long RefundId { get; set; }
    public int ShopId { get; set; }
    public long GrossMinor { get; set; }
    public long CommissionMinor { get; set; }
    public long WithholdingMinor { get; set; }
    public long NetMinor =>
        LoyalAnimal.Server.Services.Payments.Finance.PayTrFinancialBalance
            .TryCalculate(GrossMinor, CommissionMinor, WithholdingMinor, out var net)
                ? net
                : throw new InvalidOperationException("Invalid seller balance");
}
