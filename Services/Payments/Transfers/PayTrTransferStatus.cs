namespace LoyalAnimal.Server.Services.Payments.Transfers;

public enum PayTrTransferStatus
{
    Reserved,
    Approved,
    Processing,
    Unknown,
    Succeeded,
    Failed,
    Cancelled
}
