namespace LoyalAnimal.Shared;

public class CreateVetAppointmentRequest
{
    public int ClinicId { get; set; }

    public int PetId { get; set; }

    public DateTime AppointmentDateUtc { get; set; }

    public string Reason { get; set; } = string.Empty;
}
