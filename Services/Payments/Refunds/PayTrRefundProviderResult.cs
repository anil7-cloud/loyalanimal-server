namespace LoyalAnimal.Server.Services.Payments.Refunds;

public enum PayTrRefundProviderOutcome
{
    Unknown = 0,
    ReportedSuccess = 1,
    ReportedFailure = 2
}

public sealed record PayTrRefundProviderResult(
    PayTrRefundProviderOutcome Outcome,
    string MerchantOid,
    string ReferenceNo,
    long? AmountMinor);
