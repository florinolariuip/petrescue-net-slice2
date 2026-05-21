// PetRescue.Shared/Contracts.cs
namespace PetRescue.Shared;

/// <summary>
/// Animal projection returned by Animals.Api to other services. Intentionally minimal —
/// other services should never need the full entity.
/// </summary>
public record AnimalDto(int Id, string Name, string Species, string MicrochipCode);

/// <summary>
/// Medical record projection returned by Medical.Api.
/// </summary>
public record MedicalRecordDto(int Id, int AnimalId, string Disease, string Treatment, DateTime VisitDate);

/// <summary>
/// Request body for S2 (microchip batch match).
/// </summary>
public record MicrochipBatch(List<string> Codes);

/// <summary>
/// Response for S2.
/// </summary>
public record MicrochipMatchResult(int TotalInputs, int DbSize, int Found);

/// <summary>
/// Aggregation projection used by S5. The Medical service computes this by asking
/// Animals.Api for the species mapping over HTTP — that cross-service hop is exactly
/// what makes the microservice version of S5 more expensive than the monolith's.
/// </summary>
public record SpeciesVisitCount(string Species, long TotalVisits);

// NEW — Shelter Capacity Dashboard
public record ShelterCapacityDto(
    int ShelterId,
    string ShelterName,
    string Location,
    int TotalAnimals,
    int AvailableAnimals,
    double OccupancyRate,
    List<AnimalDto> AvailableList
);
