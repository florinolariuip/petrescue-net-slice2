// Program.cs
using Microsoft.EntityFrameworkCore;
using PetRescue.Medical.Api.Clients;
using PetRescue.Medical.Api.Data;
using PetRescue.Medical.Api.Infrastructure;
using PetRescue.Medical.Api.Scenarios;

var builder = WebApplication.CreateBuilder(args);

var pgConnection = Environment.GetEnvironmentVariable("PETRESCUE_PG")
    ?? throw new InvalidOperationException(
        "PETRESCUE_PG is required. Copy .env.example to .env and set your credentials.");

var redisConnection = Environment.GetEnvironmentVariable("PETRESCUE_REDIS")
    ?? throw new InvalidOperationException(
        "PETRESCUE_REDIS is required. Format: localhost:6379,password=CHANGE_ME");

var animalsBaseUrl = Environment.GetEnvironmentVariable("PETRESCUE_ANIMALS_URL")
    ?? "http://localhost:5101";

builder.Services.AddDbContext<MedicalContext>(opt => opt.UseNpgsql(pgConnection));

builder.Services.AddStackExchangeRedisCache(opt =>
{
    opt.Configuration = redisConnection;
    opt.InstanceName = "petrescue:";
});

builder.Services.AddHttpClient<AnimalsClient>(client =>
{
    client.BaseAddress = new Uri(animalsBaseUrl);
    client.Timeout = TimeSpan.FromSeconds(10);
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();
if (app.Environment.IsDevelopment()) { app.UseSwagger(); app.UseSwaggerUI(); }

app.MapGet("/health", () => Results.Ok(new
{
    service = "medical",
    status = "ok",
    toggles = new
    {
        S1_Optimized = Toggles.S1Optimized,
        S3_Optimized = Toggles.S3Optimized,
        S5_Optimized = Toggles.S5Optimized
    }
    // animalsUrl omitted — internal topology must not leak through public health endpoint
}));

app.MapS1();
app.MapS3();
app.MapS5();

app.Run();
