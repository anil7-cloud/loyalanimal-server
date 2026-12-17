using System;

namespace LoyalAnimal.Shared;

public class PetCareReminder
{
    public int Id { get; set; }
    public int PetId { get; set; }
    public int OwnerUserId { get; set; }
    public int? BookingId { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string CareType { get; set; } = "";
    public DateTime ScheduledAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public bool IsCompleted { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
