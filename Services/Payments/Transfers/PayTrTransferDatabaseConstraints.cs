namespace LoyalAnimal.Server.Services.Payments.Transfers;

public static class PayTrTransferDatabaseConstraints
{
    public const string PositiveAmount =
        "\"AmountMinor\" > 0";

    public const string PositiveShop =
        "\"ShopId\" > 0";

    public const string PositivePayment =
        "\"PaymentId\" > 0";

    public const string Currency =
        "\"Currency\" = 'TRY'";

    public const string Status =
        "\"Status\" IN (" +
        "'Reserved','Approved','Processing','Unknown'," +
        "'Succeeded','Failed','Cancelled')";
}
