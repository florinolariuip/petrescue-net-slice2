// Entities/Adopter.cs
namespace PetRescue.Adopters.Api.Entities;

public class Adopter
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
}

public class Adoption
{
    public int Id { get; set; }
    public int AnimalId { get; set; }
    public int AdopterId { get; set; }
    public DateTime AdoptionDate { get; set; }
}
