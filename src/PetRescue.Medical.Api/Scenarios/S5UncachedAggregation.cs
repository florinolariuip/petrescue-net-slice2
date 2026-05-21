// Scenarios/S5UncachedAggregation.cs
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using PetRescue.Medical.Api.Clients;
using PetRescue.Medical.Api.Data;
using PetRescue.Medical.Api.Infrastructure;

namespace PetRescue.Medical.Api.Scenarios;

/// <summary>
/// S5 — In microservices the aggregation requires data from two services.
/// Medical owns visit counts (by animal_id). Animals owns species.
///
/// Baseline: ask Animals.Api for the full species map every request, then aggregate.
/// Optimized: same logic plus a Redis cache with a 60-second TTL.
/// </summary>
public static class S5UncachedAggregation
{
    private const string CacheKey = "s5:species-stats";
    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(60);

    public static void MapS5(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/s5/heavy-statistics", async (
            MedicalContext db,
            AnimalsClient animals,
            IDistributedCache cache) =>
        {
            if (Toggles.S5Optimized)
            {
                var cached = await cache.GetStringAsync(CacheKey);
                if (cached is not null)
                {
                    var hit = JsonSerializer.Deserialize<Dictionary<string, long>>(cached)!;
                    return Results.Ok(new { source = "cache", stats = hit });
                }

                var stats = await ComputeAsync(db, animals);
                await cache.SetStringAsync(CacheKey, JsonSerializer.Serialize(stats),
                    new DistributedCacheEntryOptions { SlidingExpiration = CacheTtl });
                return Results.Ok(new { source = "db", stats });
            }
            else
            {
                var stats = await ComputeAsync(db, animals);
                return Results.Ok(new { source = "db", stats });
            }
        });
    }

    /// <summary>
    /// Aggregation needs both visit counts (here) and species (Animals.Api).
    /// We fetch the full species map, then aggregate visits by species in-memory.
    /// </summary>
    private static async Task<Dictionary<string, long>> ComputeAsync(
        MedicalContext db,
        AnimalsClient animals)
    {
        var visitCounts = await db.MedicalRecords
            .AsNoTracking()
            .GroupBy(m => m.AnimalId)
            .Select(g => new { AnimalId = g.Key, Count = g.LongCount() })
            .ToListAsync();

        var speciesMap = await animals.GetSpeciesMapAsync();

        var result = new Dictionary<string, long>();
        foreach (var v in visitCounts)
        {
            var species = speciesMap.TryGetValue(v.AnimalId, out var s) ? s : "(unknown)";
            if (!result.TryAdd(species, v.Count))
                result[species] += v.Count;
        }
        return result;
    }
}
