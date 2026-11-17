namespace LoyalAnimal.Shared;

public class VetAppointment
{
    public int Id { get; set; }
    public int ClinicId { get; set; }
    public int PetId { get; set; }
    public int UserId { get; set; }

    public DateTime AppointmentDateUtc { get; set; }

    public string Reason { get; set; } = string.Empty;
    public string Status { get; set; } = "Pending";

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
