
using System;
using System.ComponentModel.DataAnnotations;

namespace LoyalAnimal.Shared;

public class PetWeightMeasurement
{
    public int Id { get; set; }

    public int PetId { get; set; }

    public int OwnerUserId { get; set; }

    [Range(1, 2000000)]
    public int WeightGrams { get; set; }

    public DateTime MeasuredAtUtc { get; set; }

    [MaxLength(1000)]
    public string Notes { get; set; } = "";

    public DateTime CreatedAtUtc { get; set; }
        = DateTime.UtcNow;
}
