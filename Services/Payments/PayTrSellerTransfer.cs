using System.Globalization;
using LoyalAnimal.Server.Data;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;
using LoyalAnimal.Server.Models;
using LoyalAnimal.Shared;

namespace LoyalAnimal.Server.Services.Payments;

// Offline preparation only. Deductions must come from the marketplace ledger.
public sealed record SellerDeductions(long? CommissionMinor, long WithholdingMinor);

public sealed class PayTrSellerTransfer
{
    public static readonly Uri Endpoint = new("https://www.paytr.com/odeme/platform/transfer");
    public int ShopId { get; }
    public string MerchantOid { get; }
    public string TransferId { get; }
    public long SellerMinor { get; }
    public long TotalMinor { get; }
    public long CommissionMinor { get; }

    internal static long Commission(long gross, long? supplied, string? percent)
    {
        if (string.IsNullOrWhiteSpace(percent))
            return supplied ?? throw new InvalidOperationException("Commission is not configured.");
        if (!decimal.TryParse(percent, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture,
                out var rate) || rate < 0m || rate >= 100m)
            throw new InvalidOperationException("Invalid commission percentage.");
        var calculated = checked((long)decimal.Round(gross * rate / 100m, 0, MidpointRounding.AwayFromZero));
        if (supplied.HasValue && supplied.Value != calculated)
            throw new InvalidOperationException("Commission does not match configuration.");
        return calculated;
    }

    private PayTrSellerTransfer(PaymentTransaction payment, int shop, long gross, long commission, long withholding)
    {
        ShopId = shop;
        MerchantOid = payment.MerchantOid;
        TransferId = FormattableString.Invariant($"LAT{payment.Id}S{shop}");
        SellerMinor = gross - commission - withholding;
        CommissionMinor = commission;
        TotalMinor = gross;
    }

    public static async Task<IReadOnlyList<PayTrSellerTransfer>> PreviewAsync(
        AppDbContext db, long paymentId, IReadOnlyDictionary<int, SellerDeductions> deductions,
        CancellationToken ct = default)
    {
        await using var tx = db.Database.CurrentTransaction != null ? null : await db.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable, ct);
        var payment = await db.PaymentTransactions.AsNoTracking()
            .SingleAsync(x => x.Id == paymentId && x.IsTestMode, ct);
        var order = await db.Orders.AsNoTracking().SingleAsync(x =>
            x.Id == payment.ReferenceId && x.UserId == payment.BuyerUserId, ct);
        var items = await db.OrderItems.AsNoTracking().Where(x => x.OrderId == order.Id).ToListAsync(ct);
        var refunds = await db.PaymentRefunds.AsNoTracking().Where(x => x.PaymentId == paymentId).ToListAsync(ct);
        var result = Prepare(payment, order, items, deductions, refunds);
        if (tx != null) await tx.CommitAsync(ct);
        return result;
    }

    private static IReadOnlyList<PayTrSellerTransfer> Prepare(PaymentTransaction payment, Order order,
        IReadOnlyCollection<OrderItem> items, IReadOnlyDictionary<int, SellerDeductions> deductions,
        IReadOnlyCollection<PaymentRefund> refunds)
    {
        if (!payment.IsTestMode || payment.Id <= 0 || payment.Provider != "PayTR" ||
            payment.Currency != "TRY" || payment.Status != "Paid" || payment.PaidAtUtc == null ||
            payment.RefundedAtUtc != null || payment.ReceivedAmountMinor != payment.AmountMinor ||
            !PayTrPaymentRules.MatchesEnvironment(payment.MerchantOid, true) ||
            order.Status is "Cancelled" or "Canceled" || payment.Purpose != "PetShopOrder" || payment.ReferenceId != order.Id || order.Id <= 0 ||
            order.UserId <= 0 || payment.BuyerUserId != order.UserId ||
            payment.AmountMinor != PayTrPaymentRules.ToMinorUnits(order.TotalAmount) ||
            items.Count == 0 || items.Select(i => i.Id).Distinct().Count() != items.Count ||
            items.Any(i => i.OrderId != order.Id || i.ShopId <= 0 || i.Id <= 0 ||
                i.Quantity <= 0 || i.TotalPrice <= 0 || i.UnitPrice * i.Quantity != i.TotalPrice) ||
            items.Sum(i => PayTrPaymentRules.ToMinorUnits(i.TotalPrice)) != payment.AmountMinor ||
            refunds.Any(x => x.PaymentId != payment.Id || !x.IsTestMode ||
                x.Status is not ("Failed" or "Rejected")))
            throw new InvalidOperationException("Transfer cannot be prepared.");

        var percent = Environment.GetEnvironmentVariable("PAYTR_SELLER_COMMISSION_PERCENT");
        var plans = new List<PayTrSellerTransfer>();
        foreach (var group in items.GroupBy(i => i.ShopId).OrderBy(g => g.Key))
        {
            var gross = group.Sum(i => PayTrPaymentRules.ToMinorUnits(i.TotalPrice));
            if (!deductions.TryGetValue(group.Key, out var fee) || fee == null)
                throw new InvalidOperationException("Missing seller deductions.");
            var commission = Commission(gross, fee.CommissionMinor, percent);
            if (commission < 0 || commission >= gross || fee.WithholdingMinor < 0 ||
                fee.WithholdingMinor >= gross - commission)
                throw new InvalidOperationException("Invalid seller deductions.");
            plans.Add(new(payment, group.Key, gross, commission, fee.WithholdingMinor));
        }
        if (plans.Count != deductions.Count) throw new InvalidOperationException("Unexpected seller.");
        return plans;
    }

    private static bool ValidIban(string iban)
    {
        if (iban.Length != 26 || !iban.StartsWith("TR", StringComparison.Ordinal) ||
            !iban.Skip(2).All(char.IsAsciiDigit)) return false;
        var remainder = 0;
        foreach (char c in iban[4..] + "2927" + iban.Substring(2, 2))
            remainder = (remainder * 10 + c - '0') % 97;
        return remainder == 1;
    }

    public Dictionary<string, string> Build(string merchantId, string key, string salt,
        string name, string iban)
    {
        if (string.IsNullOrWhiteSpace(merchantId) || !merchantId.All(char.IsAsciiDigit) ||
            string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(salt) ||
            string.IsNullOrWhiteSpace(name) || name.Any(char.IsControl) || !ValidIban(iban))
            throw new ArgumentException("Invalid transfer details.");
        var net = SellerMinor.ToString(CultureInfo.InvariantCulture);
        var total = TotalMinor.ToString(CultureInfo.InvariantCulture);
        var message = merchantId + MerchantOid + TransferId + net + total + name + iban + salt;
        var bytes = Encoding.UTF8.GetBytes(key);
        try
        {
            return new()
            {
                ["merchant_id"] = merchantId, ["merchant_oid"] = MerchantOid,
                ["trans_id"] = TransferId, ["submerchant_amount"] = net, ["total_amount"] = total,
                ["transfer_name"] = name, ["transfer_iban"] = iban,
                ["paytr_token"] = Convert.ToBase64String(HMACSHA256.HashData(bytes, Encoding.UTF8.GetBytes(message)))
            };
        }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }
}
