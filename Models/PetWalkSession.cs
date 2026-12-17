using System;

namespace LoyalAnimal.Shared;

public class PetWalkSession
{
    public int Id { get; set; }
    public int BookingId { get; set; }
    public int PetSitterId { get; set; }
    public int PetId { get; set; }
    public DateTime? StartedAtUtc { get; set; }
    public DateTime? EndedAtUtc { get; set; }
    public double DistanceMeters { get; set; }
    public string Status { get; set; } = "Pending";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
