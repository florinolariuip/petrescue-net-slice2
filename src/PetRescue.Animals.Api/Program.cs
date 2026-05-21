// Program.cs
using Microsoft.EntityFrameworkCore;
using PetRescue.Animals.Api.Data;
using PetRescue.Animals.Api.Infrastructure;
using PetRescue.Animals.Api.Scenarios;

var builder = WebApplication.CreateBuilder(args);

var pgConnection = Environment.GetEnvironmentVariable("PETRESCUE_PG")
    ?? throw new InvalidOperationException(
        "PETRESCUE_PG is required. Copy .env.example to .env and set your credentials.");

var microchipFilePath = Environment.GetEnvironmentVariable("PETRESCUE_MICROCHIP_FILE")
    ?? "/tmp/petrescue_microchips.txt";

builder.Services.AddDbContext<AnimalsContext>(opt =>
{
    opt.UseNpgsql(pgConnection);
    opt.UseLazyLoadingProxies();
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();
if (app.Environment.IsDevelopment()) { app.UseSwagger(); app.UseSwaggerUI(); }

app.MapGet("/health", () => Results.Ok(new
{
    service = "animals",
    status = "ok",
    toggles = new
    {
        S1_Optimized = Toggles.S1Optimized,
        S2_Optimized = Toggles.S2Optimized,
        S4_Optimized = Toggles.S4Optimized
    }
}));

app.MapS2();
app.MapS4(microchipFilePath);
app.MapInternalLookups();
app.MapShelterCapacity();

app.Run();
