// Infrastructure/Toggles.cs
namespace PetRescue.Medical.Api.Infrastructure;

public static class Toggles
{
    public static bool S1Optimized => GetBool("OPTIMIZE_S1_EAGER");   // batch lookup vs per-row
    public static bool S3Optimized => GetBool("OPTIMIZE_S3_INDEX");   // informational (DB index)
    public static bool S5Optimized => GetBool("OPTIMIZE_S5_CACHE");

    private static bool GetBool(string name)
    {
        var v = Environment.GetEnvironmentVariable(name);
        return v is not null &&
            (v.Equals("1", StringComparison.OrdinalIgnoreCase)
             || v.Equals("true", StringComparison.OrdinalIgnoreCase));
    }
}
