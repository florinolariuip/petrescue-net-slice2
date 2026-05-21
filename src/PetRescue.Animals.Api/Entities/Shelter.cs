// Entities/Shelter.cs
namespace PetRescue.Animals.Api.Entities;

public class Shelter
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Location { get; set; } = "";

    public virtual ICollection<Animal> Animals { get; set; } = new List<Animal>();
}
