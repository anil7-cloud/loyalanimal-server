using System;

namespace LoyalAnimal.Shared;

public class PetSitterBooking
{
    public int Id { get; set; }
    public int PetSitterId { get; set; }
    public int ServiceId { get; set; }
    public int UserId { get; set; }
    public int PetId { get; set; }
    public DateTime StartAtUtc { get; set; }
    public DateTime EndAtUtc { get; set; }
    public decimal TotalPrice { get; set; }
    public string Currency { get; set; } = "TRY";
    public string Notes { get; set; } = "";
    public string Status { get; set; } = "Pending";
    public string PaymentStatus { get; set; } = "Unpaid";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
