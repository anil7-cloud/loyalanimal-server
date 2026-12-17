using System;

namespace LoyalAnimal.Shared;

public class PetSitter
{
    public int Id { get; set; }
    public int OwnerUserId { get; set; }
    public string DisplayName { get; set; } = "";
    public string Description { get; set; } = "";
    public string City { get; set; } = "";
    public string District { get; set; } = "";
    public string PhotoUrl { get; set; } = "";
    public int ExperienceYears { get; set; }
    public bool IsApproved { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
