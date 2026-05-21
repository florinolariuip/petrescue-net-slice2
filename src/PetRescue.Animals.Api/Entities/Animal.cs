// Entities/Animal.cs
namespace PetRescue.Animals.Api.Entities;

public class Animal
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Species { get; set; } = "";
    public string MicrochipCode { get; set; } = "";
    public string Status { get; set; } = "Available";
    public int ShelterId { get; set; }

    // Within Animals bounded context, the Shelter navigation is still valid.
    // Virtual to allow lazy-loading proxies (used by S1 anti-pattern path).
    public virtual Shelter? Shelter { get; set; }
}
