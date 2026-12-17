namespace LoyalAnimal.Server.Models;

public sealed class PetAiAnalysisHistory
{
    public long Id { get; set; }

    public int OwnerUserId { get; set; }

    public string AnalysisType { get; set; } = "";

    public string Reply { get; set; } = "";

    public string Disclaimer { get; set; } = "";

    public DateTime AnalyzedAtUtc { get; set; }
        = DateTime.UtcNow;
}
