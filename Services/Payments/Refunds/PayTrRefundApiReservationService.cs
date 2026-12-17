using LoyalAnimal.Server.Services.Payments.Idempotency;

namespace LoyalAnimal.Server.Services.Payments.Refunds;

public sealed class PayTrRefundApiReservationService
{
    private readonly PayTrResilientRefundService _service;
    private readonly PayTrRefundApiOptions _options;

    public PayTrRefundApiReservationService(
        PayTrResilientRefundService service,
        PayTrRefundApiOptions options)
    {
        _service = service;
        _options = options;
    }

    internal async Task<LoyalAnimal.Server.Services.Payments.Idempotency.PayTrIdempotentRefundResult> ReserveAsync(
        int userId,
        long paymentId,
        PayTrIdempotentRefundApiRequest request,
        CancellationToken ct)
    {
        if (!_options.WriteEnabled)
            throw new InvalidOperationException(
                "Refund writing is disabled");

        if (!PayTrIdempotentRefundApiRules.IsValid(
                userId, paymentId, request))
            throw new ArgumentException(
                "Invalid refund request");

        return await _service.ReserveWithRetryAsync(
            userId,
            paymentId,
            request.AmountMinor,
            request.Reason!.Trim(),
            request.IdempotencyKey!,
            ct);
    }
}
