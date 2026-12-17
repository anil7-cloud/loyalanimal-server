using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace LoyalAnimal.Server.Services.Payments.Refunds;

public static class PayTrRefundRequestBuilder
{
    public static readonly Uri Endpoint =
        new("https://www.paytr.com/odeme/iade");

    public static Dictionary<string, string> Build(
        string merchantId,
        string merchantKey,
        string merchantSalt,
        string merchantOid,
        long amountMinor,
        string referenceNo)
    {
        if (string.IsNullOrWhiteSpace(merchantId)
            || string.IsNullOrWhiteSpace(merchantKey)
            || string.IsNullOrWhiteSpace(merchantSalt)
            || string.IsNullOrWhiteSpace(merchantOid)
            || string.IsNullOrWhiteSpace(referenceNo)
            || !Regex.IsMatch(
                merchantId, @"\A[0-9]{1,32}\z")
            || !Regex.IsMatch(
                merchantOid, @"\A[A-Za-z0-9]{1,64}\z")
            || !Regex.IsMatch(
                referenceNo, @"\A[A-Za-z0-9]{1,64}\z"))
        {
            throw new ArgumentException(
                "Geçersiz iade bilgileri.");
        }

        var amount =
            PayTrRefundRules.FormatAmount(amountMinor);

        var payload =
            merchantId + merchantOid +
            amount + merchantSalt;

        var key = Encoding.UTF8.GetBytes(merchantKey);

        try
        {
            using var hmac = new HMACSHA256(key);

            var hash = hmac.ComputeHash(
                Encoding.UTF8.GetBytes(payload));

            return new Dictionary<string, string>
            {
                ["merchant_id"] = merchantId,
                ["merchant_oid"] = merchantOid,
                ["return_amount"] = amount,
                ["reference_no"] = referenceNo,
                ["paytr_token"] =
                    Convert.ToBase64String(hash)
            };
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }
}
