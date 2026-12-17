using System.Data;
using Microsoft.EntityFrameworkCore;
using LoyalAnimal.Server.Data;
using LoyalAnimal.Server.Models;

namespace LoyalAnimal.Server.Services.Payments;

public sealed class PayTrPaymentCreationService
{
    private readonly AppDbContext _db;
    private readonly PayTrOptions _options;
    private readonly PayTrPaymentTargetService _targets;

    public PayTrPaymentCreationService(
        AppDbContext db,
        PayTrOptions options,
        PayTrPaymentTargetService targets)
    {
        _db = db;
        _options = options;
        _targets = targets;
    }

    public async Task<PaymentTransaction?> CreateAsync(
        int userId,
        string purpose,
        long referenceId,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        if (!_options.IsConfigured)
            return null;

        // Live payment remains disabled.
        if (!_options.TestMode)
            return null;

        await using var tx =
            await _db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, ct);

        var target = await _targets.GetAsync(
            userId,
            purpose,
            referenceId,
            ct);

        if (target is null)
            return null;

        var previous = await _db.PaymentTransactions
            .AsNoTracking()
            .AnyAsync(x =>
                x.Purpose == purpose &&
                x.ReferenceId == referenceId &&
                x.IsTestMode == _options.TestMode &&
                !(purpose == PaymentPurpose.PetShopOrder && x.Status == "Failed" &&
                  x.BuyerUserId == userId && x.Provider == "PayTR" && x.Currency == "TRY" &&
                  x.FailedAtUtc != null && x.LastCallbackAtUtc != null && x.PaidAtUtc == null &&
                  x.RefundedAtUtc == null && x.ReceivedAmountMinor == 0),
                ct);

        // Only a confirmed failure with zero collected funds permits another attempt.
        if (previous)
            return null;

        var payment = new PaymentTransaction
        {
            BuyerUserId = target.BuyerUserId,
            MerchantOid =
                PayTrPaymentRules.CreateMerchantOid(
                    _options.TestMode),
            Provider = "PayTR",
            Purpose = target.Purpose,
            ReferenceId = target.ReferenceId,
            AmountMinor = target.AmountMinor,
            Currency = "TRY",
            Status = PaymentTransactionStatus.Pending,
            IsTestMode = _options.TestMode,
            CreatedAtUtc = DateTime.UtcNow
        };

        _db.PaymentTransactions.Add(payment);

        await _db.SaveChangesAsync(ct);

        await tx.CommitAsync(ct);

        return payment;
    }
}
