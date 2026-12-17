using System;

namespace LoyalAnimal.Shared;

public class PetWalkPhoto
{
    public int Id { get; set; }
    public int WalkSessionId { get; set; }
    public int UploadedByUserId { get; set; }
    public string PhotoUrl { get; set; } = "";
    public string Description { get; set; } = "";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
