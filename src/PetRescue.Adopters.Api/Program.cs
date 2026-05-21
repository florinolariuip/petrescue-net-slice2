// Program.cs
using System.Net;
using Microsoft.EntityFrameworkCore;
using PetRescue.Adopters.Api.Data;

var builder = WebApplication.CreateBuilder(args);

var pgConnection = Environment.GetEnvironmentVariable("PETRESCUE_PG")
    ?? throw new InvalidOperationException(
        "PETRESCUE_PG is required. Copy .env.example to .env and set your credentials.");

builder.Services.AddDbContext<AdoptersContext>(opt => opt.UseNpgsql(pgConnection));

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();
if (app.Environment.IsDevelopment()) { app.UseSwagger(); app.UseSwaggerUI(); }

app.MapGet("/health", () => Results.Ok(new { service = "adopters", status = "ok" }));

var internal_ = app.MapGroup("/internal")
    .AddEndpointFilter(async (ctx, next) =>
    {
        var remote = ctx.HttpContext.Connection.RemoteIpAddress;
        if (remote is null || !IPAddress.IsLoopback(remote))
            return Results.StatusCode(403);
        return await next(ctx);
    });

internal_.MapGet("/adopters/count", async (AdoptersContext db) =>
    Results.Ok(new { count = await db.Adopters.CountAsync() }));

internal_.MapGet("/adoptions/count", async (AdoptersContext db) =>
    Results.Ok(new { count = await db.Adoptions.CountAsync() }));

app.Run();
