namespace LoyalAnimal.Server.Services.Payments.Refunds;

public static class PayTrRefundDisplayStatus
{
    public static string GetText(string? status)
        => status switch
        {
            "Requested" => "İade talebi alındı",
            "Approved" => "İade talebi onaylandı",
            "Processing" => "İade işlemi devam ediyor",
            "Succeeded" => "İade işlemi tamamlandı",
            "Rejected" => "İade talebi reddedildi",
            "Unknown" => "İade sonucu doğrulanıyor",
            "Failed" => "İade işlemi başarısız",
            _ => "İade durumu bilinmiyor"
        };

    public static bool IsFinal(string? status)
        => status is "Succeeded" or "Rejected" or "Failed";
}
