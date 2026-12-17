using System;

namespace LoyalAnimal.Shared;

public class PetSitterAvailability
{
    public int Id { get; set; }
    public int PetSitterId { get; set; }
    public DateTime StartAtUtc { get; set; }
    public DateTime EndAtUtc { get; set; }
    public bool IsAvailable { get; set; } = true;
}
