using LoyalAnimal.Server.Services.Payments.Finance;

namespace LoyalAnimal.Server.Services.Payments.Transfers;

public sealed record PayTrTransferBalanceSnapshot(
    long EarnedMinor,
    long ReservedMinor,
    long TransferredMinor)
{
    public bool IsValid =>
        EarnedMinor >= 0 &&
        ReservedMinor >= 0 &&
        TransferredMinor >= 0 &&
        TransferredMinor <= EarnedMinor &&
        ReservedMinor <= EarnedMinor - TransferredMinor;

    public long AvailableMinor =>
        IsValid
            ? EarnedMinor - TransferredMinor - ReservedMinor
            : throw new InvalidOperationException(
                "Invalid seller balance");

    public bool CanReserve(long amountMinor)
    {
        return IsValid &&
            PayTrTransferFinancialRules.CanTransfer(
                EarnedMinor,
                ReservedMinor,
                TransferredMinor,
                amountMinor);
    }
}
