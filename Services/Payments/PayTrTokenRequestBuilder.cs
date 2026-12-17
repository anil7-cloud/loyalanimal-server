using System.Globalization;
using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LoyalAnimal.Server.Models;

namespace LoyalAnimal.Server.Services.Payments;

public sealed record PayTrBasketItem(
    string Name,
    decimal UnitPrice,
    int Quantity);

public sealed record PayTrCustomer(
    string Email,
    string Name,
    string Address,
    string Phone,
    string IpAddress);

public sealed class PayTrTokenRequestBuilder
{
    private readonly PayTrOptions _options;

    public PayTrTokenRequestBuilder(PayTrOptions options)
    {
        _options = options;
    }

    public Dictionary<string, string> Build(
        PaymentTransaction payment,
        PayTrCustomer customer,
        IReadOnlyList<PayTrBasketItem> basket)
    {
        if (!_options.IsConfigured)
            throw new InvalidOperationException(
                "PayTR is disabled.");

        ArgumentNullException.ThrowIfNull(payment);
        ArgumentNullException.ThrowIfNull(customer);
        ArgumentNullException.ThrowIfNull(basket);

        if (payment.Id <= 0 ||
            payment.BuyerUserId <= 0 ||
            payment.ReferenceId <= 0 ||
            payment.Provider != "PayTR" ||
            payment.Currency != "TRY" ||
            payment.Status != PaymentTransactionStatus.Pending ||
            !PaymentPurpose.IsValid(payment.Purpose) ||
            payment.AmountMinor <= 0 ||
            payment.IsTestMode != _options.TestMode ||
            !PayTrPaymentRules.MatchesEnvironment(
                payment.MerchantOid, payment.IsTestMode))
        {
            throw new InvalidOperationException(
                "Invalid payment transaction.");
        }

        if (!IPAddress.TryParse(
                customer.IpAddress, out var ip) ||
            IPAddress.IsLoopback(ip) ||
            customer.IpAddress.Length > 39)
        {
            throw new ArgumentException(
                "Invalid customer IP.");
        }

        if (string.IsNullOrWhiteSpace(customer.Email) ||
            customer.Email.Length > 100 ||
            customer.Email.Any(c => c > 127) ||
            !MailAddress.TryCreate(
                customer.Email, out var email) ||
            email.Address != customer.Email)
        {
            throw new ArgumentException(
                "Invalid customer email.");
        }

        ValidateText(customer.Name, 60);
        ValidateText(customer.Address, 400);
        ValidateText(customer.Phone, 20);

        if (basket.Count == 0 || basket.Count > 100)
            throw new ArgumentException(
                "Invalid basket.");

        long total = 0;

        var rows = new List<object[]>();

        foreach (var item in basket)
        {
            ValidateText(item.Name, 200);

            if (item.Quantity <= 0 ||
                item.Quantity > 1000)
            {
                throw new ArgumentException(
                    "Invalid quantity.");
            }

            var unitMinor =
                PayTrPaymentRules.ToMinorUnits(
                    item.UnitPrice);

            total = checked(
                total + checked(
                    unitMinor * item.Quantity));

            rows.Add(new object[]
            {
                item.Name,
                item.UnitPrice.ToString(
                    "F2",
                    CultureInfo.InvariantCulture),
                item.Quantity
            });
        }

        if (total != payment.AmountMinor)
            throw new InvalidOperationException(
                "Basket total mismatch.");

        var userBasket = Convert.ToBase64String(
            JsonSerializer.SerializeToUtf8Bytes(rows));

        var amount =
            PayTrPaymentRules.FormatMinorUnits(
                payment.AmountMinor);

        var testMode =
            payment.IsTestMode ? "1" : "0";

        const string noInstallment = "1";
        const string maxInstallment = "0";
        const string currency = "TL";

        var message = string.Concat(
            _options.MerchantId,
            customer.IpAddress,
            payment.MerchantOid,
            customer.Email,
            amount,
            userBasket,
            noInstallment,
            maxInstallment,
            currency,
            testMode,
            _options.MerchantSalt);

        var key = Encoding.UTF8.GetBytes(
            _options.MerchantKey);

        string token;

        try
        {
            token = Convert.ToBase64String(
                HMACSHA256.HashData(
                    key,
                    Encoding.UTF8.GetBytes(message)));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }

        return new Dictionary<string, string>
        {
            ["merchant_id"] = _options.MerchantId,
            ["user_ip"] = customer.IpAddress,
            ["merchant_oid"] = payment.MerchantOid,
            ["email"] = customer.Email,
            ["payment_amount"] = amount,
            ["user_basket"] = userBasket,
            ["paytr_token"] = token,
            ["no_installment"] = noInstallment,
            ["max_installment"] = maxInstallment,
            ["currency"] = currency,
            ["test_mode"] = testMode,
            ["debug_on"] = "0",
            ["timeout_limit"] = "15",
            ["lang"] = "tr",
            ["user_name"] = customer.Name,
            ["user_address"] = customer.Address,
            ["user_phone"] = customer.Phone,
            ["merchant_ok_url"] =
                "https://loyalanimal-server-1.onrender.com/payments/result/success",
            ["merchant_fail_url"] =
                "https://loyalanimal-server-1.onrender.com/payments/result/failure"
        };
    }

    private static void ValidateText(
        string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value) ||
            value.Length > maxLength ||
            value.Any(char.IsControl))
        {
            throw new ArgumentException(
                "Invalid payment field.");
        }
    }
}
