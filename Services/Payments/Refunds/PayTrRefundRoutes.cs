namespace LoyalAnimal.Server.Services.Payments.Refunds;

public static class PayTrRefundRoutes
{
    public const string History =
        "/payments/{paymentId:long}/refunds";

    public const string Detail =
        "/payments/refunds/{refundId:long}";

    public const string AdminDecision =
        "/admin/payments/refunds/{refundId:long}/decision";
}
