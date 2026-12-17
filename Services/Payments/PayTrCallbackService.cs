using System.Data;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using LoyalAnimal.Server.Data;
using LoyalAnimal.Server.Models;

namespace LoyalAnimal.Server.Services.Payments;

public enum PayTrCallbackResult
{
    InvalidSignature,
    InvalidEnvironment,
    PaymentNotFound,
    Duplicate,
    Recorded,
    ReviewRequired
}

public sealed class PayTrCallbackService
{
    private readonly AppDbContext _db;
    private readonly PayTrOptions _options;
    private readonly PayTrCallbackVerifier _verifier;

    public PayTrCallbackService(
        AppDbContext db,
        PayTrOptions options,
        PayTrCallbackVerifier verifier)
    {
        _db = db;
        _options = options;
        _verifier = verifier;
    }

    public async Task<PayTrCallbackResult> ProcessAsync(
        string merchantOid,
        string status,
        string totalAmount,
        string hash,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        if (!_verifier.Verify(
                merchantOid,
                status,
                totalAmount,
                hash))
        {
            return PayTrCallbackResult.InvalidSignature;
        }

        if (!PayTrPaymentRules.MatchesEnvironment(
                merchantOid, _options.TestMode))
        {
            return PayTrCallbackResult.InvalidEnvironment;
        }

        var receivedAmount = long.Parse(
            totalAmount,
            CultureInfo.InvariantCulture);

        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, ct);

        var payment =
            await _db.PaymentTransactions
                .SingleOrDefaultAsync(
                    x => x.MerchantOid == merchantOid,
                    ct);

        if (payment is null)
            return PayTrCallbackResult.PaymentNotFound;

        if (payment.IsTestMode != _options.TestMode ||
            payment.Provider != "PayTR" ||
            payment.Currency != "TRY" ||
            !PaymentPurpose.IsValid(payment.Purpose) ||
            payment.AmountMinor <= 0)
        {
            return PayTrCallbackResult.InvalidEnvironment;
        }

        if (payment.Status is "Paid" or "PartiallyRefunded" or "Refunded")
        {
            return status == "success" &&
                payment.ReceivedAmountMinor == receivedAmount
                ? PayTrCallbackResult.Duplicate
                : PayTrCallbackResult.ReviewRequired;
        }

        if (payment.Status == PaymentTransactionStatus.Failed)
        {
            if (status == "failed" && payment.ReceivedAmountMinor == receivedAmount)
                return PayTrCallbackResult.Duplicate;

            // A conflicting signed callback invalidates the zero-amount retry condition.
            // Preserve Failed because a later attempt may already occupy the active index.
            if (payment.IsTestMode && payment.ReceivedAmountMinor == 0)
            {
                payment.ReceivedAmountMinor = null;
                payment.LastCallbackAtUtc = DateTime.UtcNow;
                await _db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
            }
            return PayTrCallbackResult.ReviewRequired;
        }


        // PAYTR REVIEW CALLBACK IDEMPOTENCY

        if (payment.Status ==
            PaymentTransactionStatus.ReviewRequired &&
            status == "success" &&
            payment.LastCallbackAtUtc.HasValue &&
            payment.ReceivedAmountMinor == receivedAmount)
        {
            return PayTrCallbackResult.Duplicate;
        }

        if (payment.Status !=
            PaymentTransactionStatus.Pending)
        {
            return PayTrCallbackResult.ReviewRequired;
        }

        var now = DateTime.UtcNow;

        payment.LastCallbackAtUtc = now;
        payment.ReceivedAmountMinor = receivedAmount;

        if (status == "failed")
        {
            payment.Status =
                PaymentTransactionStatus.Failed;

            payment.FailedAtUtc = now;

            await _db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            return PayTrCallbackResult.Recorded;
        }

        // A sandbox receipt never settles an order or releases seller funds.
        if (_options.RefundSandbox && payment.IsTestMode &&
            payment.Purpose == PaymentPurpose.PetShopOrder &&
            receivedAmount == payment.AmountMinor &&
            (await new PayTrPaymentTargetService(_db).GetAsync(
                payment.BuyerUserId, payment.Purpose, payment.ReferenceId, ct))?.AmountMinor == receivedAmount &&
            !await _db.PaymentTransactions.AnyAsync(x => x.Id < payment.Id &&
                x.IsTestMode && x.Purpose == payment.Purpose && x.ReferenceId == payment.ReferenceId &&
                x.Status == "Failed" && (x.ReceivedAmountMinor == null || x.ReceivedAmountMinor != 0), ct))
        {
            payment.Status = PaymentTransactionStatus.Paid;
            payment.PaidAtUtc = now;
            await _db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return PayTrCallbackResult.Recorded;
        }

        payment.Status =
            PaymentTransactionStatus.ReviewRequired;

        await _db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return PayTrCallbackResult.ReviewRequired;
    }
}
