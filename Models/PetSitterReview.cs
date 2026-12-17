using System;

namespace LoyalAnimal.Shared;

public class PetSitterReview
{
    public int Id { get; set; }
    public int PetSitterId { get; set; }
    public int BookingId { get; set; }
    public int UserId { get; set; }
    public int Rating { get; set; }
    public string Comment { get; set; } = "";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
