namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public static class GoogleAcknowledgementRules
{
    public static bool IsAcknowledged(string? state)
        => state == "ACKNOWLEDGEMENT_STATE_ACKNOWLEDGED";

    public static bool IsPending(string? state)
        => state == "ACKNOWLEDGEMENT_STATE_PENDING";

    public static bool CanAcknowledge(
        string? productId,
        string? purchaseToken,
        string? state,
        bool providerVerified,
        bool ownershipVerified,
        bool persisted,
        bool sandbox)
    {
        if (!providerVerified ||
            !ownershipVerified ||
            !persisted ||
            sandbox)
            return false;

        if (StoreSubscriptionRules.ResolvePlan(productId)
            is null)
            return false;

        if (!StorePurchaseSecurity.IsValidReference(
            purchaseToken))
            return false;

        return IsPending(state);
    }
}
