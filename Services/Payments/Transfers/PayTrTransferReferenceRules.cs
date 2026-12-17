namespace LoyalAnimal.Server.Services.Payments.Transfers;

public static class PayTrTransferReferenceRules
{
    public static bool IsValid(string? reference)
    {
        if (reference == null ||
            reference.Length != 35 ||
            !reference.StartsWith("LAT", StringComparison.Ordinal))
            return false;

        for (var i = 3; i < reference.Length; i++)
        {
            var c = reference[i];

            if (!(c >= '0' && c <= '9') &&
                !(c >= 'A' && c <= 'F'))
                return false;
        }

        return true;
    }
}
