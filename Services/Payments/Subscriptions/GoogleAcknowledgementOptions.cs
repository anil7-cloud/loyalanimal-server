namespace LoyalAnimal.Server.Services.Payments.Subscriptions;

public sealed class GoogleAcknowledgementOptions
{
    public bool Enabled =>
        string.Equals(
            Environment.GetEnvironmentVariable(
                "GOOGLE_ACKNOWLEDGEMENT_ENABLED"),
            "true",
            StringComparison.OrdinalIgnoreCase);
}
