// Scenarios/S3MissingIndex.cs
using Microsoft.EntityFrameworkCore;
using PetRescue.Medical.Api.Data;
using PetRescue.Medical.Api.Infrastructure;

namespace PetRescue.Medical.Api.Scenarios;

public static class S3MissingIndex
{
    private const int IterationCount = 500;
    private const string TargetDisease = "Parvovirus";

    public static void MapS3(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/s3/disease-search", async (MedicalContext db) =>
        {
            int total = 0;
            for (int i = 0; i < IterationCount; i++)
            {
                var count = await db.MedicalRecords
                    .FromSqlRaw("SELECT * FROM medical.medical_records WHERE disease = {0}", TargetDisease)
                    .AsNoTracking()
                    .CountAsync();
                total += count;
            }
            return Results.Ok(new
            {
                iterations = IterationCount,
                disease = TargetDisease,
                total,
                indexed = Toggles.S3Optimized
            });
        });
    }
}
