// Scenarios/S2AlgorithmicComplexity.cs
using Microsoft.EntityFrameworkCore;
using PetRescue.Animals.Api.Data;
using PetRescue.Animals.Api.Infrastructure;
using PetRescue.Shared;

namespace PetRescue.Animals.Api.Scenarios;

/// <summary>
/// S2 — identical to monolith S2. The microservice version adds one network hop
/// (gateway → animals) but the work is the same.
/// </summary>
public static class S2AlgorithmicComplexity
{
    public static void MapS2(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/s2/microchip-match", async (MicrochipBatch input, AnimalsContext db) =>
        {
            var allCodes = await db.Animals
                .AsNoTracking()
                .Select(a => a.MicrochipCode)
                .ToListAsync();

            int found = 0;
            if (Toggles.S2Optimized)
            {
                var index = new HashSet<string>(allCodes);
                foreach (var c in input.Codes) if (index.Contains(c)) found++;
            }
            else
            {
                foreach (var c in input.Codes) if (allCodes.Contains(c)) found++;
            }

            return Results.Ok(new MicrochipMatchResult(input.Codes.Count, allCodes.Count, found));
        });
    }
}
