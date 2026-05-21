// Clients/AnimalsClient.cs
using System.Net.Http.Json;
using PetRescue.Shared;

namespace PetRescue.Medical.Api.Clients;

/// <summary>
/// Typed HttpClient for the Animals.Api internal endpoints.
/// Base URL is configured via PETRESCUE_ANIMALS_URL environment variable.
///
/// The methods here are what produce the *inter-service* version of the N+1 anti-pattern:
/// GetByIdAsync called in a loop generates one HTTP round-trip per animal.
/// </summary>
public class AnimalsClient
{
    private readonly HttpClient _http;
    public AnimalsClient(HttpClient http) => _http = http;

    /// <summary>One animal by id. Used by the S1 baseline path (per-row hop).</summary>
    public async Task<AnimalDto?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        return await _http.GetFromJsonAsync<AnimalDto>($"/internal/animals/{id}", ct);
    }

    /// <summary>Batch lookup by ids. Used by the S1 optimized path (single hop).</summary>
    public async Task<List<AnimalDto>> GetByIdsAsync(IEnumerable<int> ids, CancellationToken ct = default)
    {
        var idsCsv = string.Join(",", ids);
        var rows = await _http.GetFromJsonAsync<List<AnimalDto>>($"/internal/animals?ids={idsCsv}", ct);
        return rows ?? new List<AnimalDto>();
    }

    /// <summary>Full id -> species map. Used by S5 aggregation.</summary>
    public async Task<Dictionary<int, string>> GetSpeciesMapAsync(CancellationToken ct = default)
    {
        var map = await _http.GetFromJsonAsync<Dictionary<int, string>>("/internal/animals/species-map", ct);
        return map ?? new Dictionary<int, string>();
    }
}
