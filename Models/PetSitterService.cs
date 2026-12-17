using System;

namespace LoyalAnimal.Shared;

public class PetSitterService
{
    public int Id { get; set; }
    public int PetSitterId { get; set; }
    public string ServiceType { get; set; } = "";
    public string Description { get; set; } = "";
    public decimal Price { get; set; }
    public string Currency { get; set; } = "TRY";
    public int DurationMinutes { get; set; }
    public bool IsActive { get; set; }
}
