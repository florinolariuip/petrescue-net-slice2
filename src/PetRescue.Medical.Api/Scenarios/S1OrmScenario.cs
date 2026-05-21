// Scenarios/S1OrmScenario.cs
using Microsoft.EntityFrameworkCore;
using PetRescue.Medical.Api.Clients;
using PetRescue.Medical.Api.Data;
using PetRescue.Medical.Api.Infrastructure;

namespace PetRescue.Medical.Api.Scenarios;

/// <summary>
/// S1 — In the microservice topology, the N+1 anti-pattern crosses service boundaries.
///
/// Baseline: load all medical records, then for each one issue a separate HTTP call to
/// Animals.Api to fetch the animal name. This is N+1 amplified by network latency.
///
/// Optimized: load all medical records, collect distinct animal ids, issue a single batch
/// HTTP call to Animals.Api, then join in-memory. One network hop instead of N.
///
/// Important: the cost difference between baseline and optimized here is much larger than
/// in the monolith. That is a finding the paper can present.
/// </summary>
public static class S1OrmScenario
{
    public static void MapS1(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/s1/medical-records", async (MedicalContext db, AnimalsClient animals) =>
        {
            var records = await db.MedicalRecords.AsNoTracking().ToListAsync();

            List<object> projected;

            if (Toggles.S1Optimized)
            {
                // Optimized: one batch hop.
                var ids = records.Select(r => r.AnimalId).Distinct().ToList();
                var animalDict = (await animals.GetByIdsAsync(ids))
                    .ToDictionary(a => a.Id);

                projected = records.Select(r =>
                {
                    animalDict.TryGetValue(r.AnimalId, out var a);
                    return (object)new { r.Id, r.Disease, r.Treatment, AnimalName = a?.Name ?? "(unknown)" };
                }).ToList();
            }
            else
            {
                // Baseline: one HTTP hop per record. Network-amplified N+1.
                projected = new List<object>(records.Count);
                foreach (var r in records)
                {
                    var a = await animals.GetByIdAsync(r.AnimalId);
                    projected.Add(new { r.Id, r.Disease, r.Treatment, AnimalName = a?.Name ?? "(unknown)" });
                }
            }

            return Results.Ok(new { count = projected.Count, sample = projected.Take(3) });
        });
    }
}
