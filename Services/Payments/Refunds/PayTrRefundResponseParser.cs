using System.Globalization;
using System.Text.Json;
using LoyalAnimal.Server.Models;

namespace LoyalAnimal.Server.Services.Payments.Refunds;

public static class PayTrRefundResponseParser
{
    public static PayTrRefundProviderResult Parse(string json, PaymentTransaction payment, PaymentRefund refund)
    {
        var unknown = new PayTrRefundProviderResult(PayTrRefundProviderOutcome.Unknown, "", "", null);
        if (string.IsNullOrEmpty(json) || json.Length > 16384) return unknown;
        try
        {
            using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 8 });
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return unknown;
            var keys = new HashSet<string>();
            foreach (var prop in root.EnumerateObject())
                if (!keys.Add(prop.Name)) return unknown;
            string Field(string name) => root.TryGetProperty(name, out var value) &&
                value.ValueKind is JsonValueKind.String or JsonValueKind.Number ? value.ToString() : "";
            if (Field("status") != "success" ||
                !decimal.TryParse(Field("return_amount"), NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture, out var amount) || amount <= 0 ||
                amount != refund.AmountMinor / 100m) return unknown;
            var result = new PayTrRefundProviderResult(PayTrRefundProviderOutcome.ReportedSuccess,
                Field("merchant_oid"), Field("reference_no"), refund.AmountMinor);
            return PayTrRefundProviderGuard.MatchesReportedSuccess(payment, refund, result)
                ? result : unknown;
        }
        catch (JsonException) { return unknown; }
    }
}
