// Infrastructure/Toggles.cs
namespace PetRescue.Animals.Api.Infrastructure;

public static class Toggles
{
    public static bool S1Optimized => GetBool("OPTIMIZE_S1_EAGER");
    public static bool S2Optimized => GetBool("OPTIMIZE_S2_HASHSET");
    public static bool S4Optimized => GetBool("OPTIMIZE_S4_MMAP");

    private static bool GetBool(string name)
    {
        var v = Environment.GetEnvironmentVariable(name);
        return v is not null &&
            (v.Equals("1", StringComparison.OrdinalIgnoreCase)
             || v.Equals("true", StringComparison.OrdinalIgnoreCase));
    }
}
