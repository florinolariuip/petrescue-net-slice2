using Microsoft.EntityFrameworkCore;
using PetRescue.Animals.Api.Data;
using PetRescue.Shared;

namespace PetRescue.Animals.Api.Scenarios;

public static class ShelterCapacity
{
    public static void MapShelterCapacity(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/shelters/capacity", async (AnimalsContext db) =>
        {
            // Server-side projection: WHERE status='Available' runs in SQL, not in C#.
            var shelters = await db.Shelters
                .AsNoTracking()
                .Select(s => new
                {
                    s.Id, s.Name, s.Location,
                    TotalAnimals = s.Animals.Count,
                    Available = s.Animals
                        .Where(a => a.Status == "Available")
                        .Select(a => new AnimalDto(a.Id, a.Name, a.Species, a.MicrochipCode))
                        .ToList()
                })
                .ToListAsync();

            var result = shelters.Select(s => new ShelterCapacityDto(
                ShelterId: s.Id,
                ShelterName: s.Name,
                Location: s.Location,
                TotalAnimals: s.TotalAnimals,
                AvailableAnimals: s.Available.Count,
                // OccupancyRate requires a Capacity field on Shelter — tracked as OQ-01 in REQUIREMENTS.md.
                OccupancyRate: 0.0,
                AvailableList: s.Available
            )).ToList();

            return Results.Ok(result);
        });
    }
}
