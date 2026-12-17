using System;

namespace LoyalAnimal.Shared;

public class PetWalkEvent
{
    public int Id { get; set; }
    public int WalkSessionId { get; set; }
    public string EventType { get; set; } = "";
    public string Notes { get; set; } = "";
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
