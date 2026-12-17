namespace LoyalAnimal.Server.Services.Payments.Refunds;

public static class PayTrRefundHttpResultRules
{
    public static int StatusCode(
        string? reservationStatus,
        long? refundId)
    {
        return reservationStatus switch
        {
            "Created" when refundId > 0 => 201,
            "Existing" when refundId > 0 => 200,
            "Conflict" => 409,
            "Rejected" => 409,
            _ => 503
        };
    }
}
