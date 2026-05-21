// Scenarios/S4FileIO.cs
using System.IO.MemoryMappedFiles;
using System.Text;
using PetRescue.Animals.Api.Infrastructure;

namespace PetRescue.Animals.Api.Scenarios;

public static class S4FileIO
{
    private const string TargetChip = "CHIP-TARGET-MARKER";

    public static void MapS4(this IEndpointRouteBuilder app, string microchipFilePath)
    {
        app.MapGet("/api/s4/file-search", () =>
        {
            if (!File.Exists(microchipFilePath))
                return Results.Problem(
                    title: "Microchip file not found",
                    detail: $"Expected at: {microchipFilePath}. Run prepare_data.sh first.",
                    statusCode: 404);

            bool found;
            long bytesScanned = 0;

            if (Toggles.S4Optimized)
            {
                using var mmf = MemoryMappedFile.CreateFromFile(microchipFilePath, FileMode.Open);
                using var view = mmf.CreateViewStream();
                using var reader = new StreamReader(view, Encoding.ASCII);
                found = false;
                string? line;
                while ((line = reader.ReadLine()) != null)
                {
                    bytesScanned += line.Length;
                    if (line.Contains(TargetChip, StringComparison.Ordinal)) { found = true; break; }
                }
            }
            else
            {
                var lines = File.ReadAllLines(microchipFilePath);
                found = false;
                foreach (var line in lines)
                {
                    bytesScanned += line.Length;
                    if (line.Contains(TargetChip, StringComparison.Ordinal)) { found = true; break; }
                }
            }

            return Results.Ok(new { found, bytesScanned, mmap = Toggles.S4Optimized });
        });
    }
}
