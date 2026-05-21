// Scenarios/InternalLookups.cs
using System.Net;
using Microsoft.EntityFrameworkCore;
using PetRescue.Animals.Api.Data;
using PetRescue.Shared;

namespace PetRescue.Animals.Api.Scenarios;

/// <summary>
/// Internal endpoints consumed by other services.
/// Not routed through the gateway; protected by loopback-only filter.
/// </summary>
public static class InternalLookups
{
    public static void MapInternalLookups(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/internal")
            .AddEndpointFilter(async (ctx, next) =>
            {
                var remote = ctx.HttpContext.Connection.RemoteIpAddress;
                if (remote is null || !IPAddress.IsLoopback(remote))
                    return Results.StatusCode(403);
                return await next(ctx);
            });

        group.MapGet("/animals/{id:int}", async (int id, AnimalsContext db) =>
        {
            var a = await db.Animals.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            return a is null
                ? Results.NotFound()
                : Results.Ok(new AnimalDto(a.Id, a.Name, a.Species, a.MicrochipCode));
        });

        group.MapGet("/animals", async (string ids, AnimalsContext db) =>
        {
            var parsed = new HashSet<int>();
            foreach (var part in ids.Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                if (!int.TryParse(part.Trim(), out var id))
                    return Results.BadRequest($"Invalid id '{part}' in ids parameter.");
                parsed.Add(id);
            }
            if (parsed.Count > 500)
                return Results.BadRequest("Maximum 500 ids per request.");

            var rows = await db.Animals.AsNoTracking()
                .Where(a => parsed.Contains(a.Id))
                .Select(a => new AnimalDto(a.Id, a.Name, a.Species, a.MicrochipCode))
                .ToListAsync();
            return Results.Ok(rows);
        });

        group.MapGet("/animals/species-map", async (AnimalsContext db) =>
        {
            var rows = await db.Animals.AsNoTracking()
                .Select(a => new { a.Id, a.Species })
                .ToListAsync();
            return Results.Ok(rows.ToDictionary(x => x.Id, x => x.Species));
        });
    }
}
