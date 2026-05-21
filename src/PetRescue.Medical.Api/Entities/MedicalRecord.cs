// Entities/MedicalRecord.cs
namespace PetRescue.Medical.Api.Entities;

public class MedicalRecord
{
    public int Id { get; set; }
    // No navigation property to Animal — that lives in another service.
    // We only keep the foreign-key value as a plain integer.
    public int AnimalId { get; set; }
    public string Disease { get; set; } = "";
    public string Treatment { get; set; } = "";
    public DateTime VisitDate { get; set; }
}
