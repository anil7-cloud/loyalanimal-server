namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public enum StoreLifecycleResult
{
    Unknown = 0,
    Active = 1,
    Expired = 2,
    Revoked = 3,
    Refunded = 4,
    TemporaryFailure = 5,
    RequiresVerification = 6
}
