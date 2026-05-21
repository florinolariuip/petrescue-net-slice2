# Code Review — PetRescue Slice 2 (Hand-Crafted)

> Last reviewed by /review. Fixed by /fix on 2026-05-21.
> Status: ✅ NO BLOCKING ISSUES — /publish ALLOWED

## Blocking Issues

None. ✅ All blocking issues resolved by /fix on 2026-05-21.

### Previously Blocking (resolved)

- [BLOCK-01] `InternalLookups.cs:28` — `int.Parse` on unsanitised `ids` query string threw unhandled 500 — ✅ Fixed: replaced with `int.TryParse` loop + 400 on invalid input + 500-ID cap
- [BLOCK-02] `S4FileIO.cs:21,34` — No file-exists guard, unhandled `FileNotFoundException` — ✅ Fixed: `File.Exists` check returns `Results.Problem(404)` before attempting open

---

## Warnings

- [WARN-01] `UseLazyLoadingProxies()` registered globally on `AnimalsContext` — risky for future query paths
- [WARN-02] `ShelterCapacity.cs` — server-side filter fixed; `OccupancyRate` returns `0.0` pending `Capacity` field (OQ-01)
- [WARN-03] `S1OrmScenario.cs:55` — response silently truncated to 3 sample records with no indication in contract
- [WARN-04] Gateway YARP destinations use `localhost` — breaks in container deployment
- [WARN-05] No retry/circuit-breaker on `AnimalsClient`; HTTP timeout reduced from 120s to 10s ✅

## Suggestions

- [SUGG-01] Thread `CancellationToken` from endpoint handlers into DB/HTTP calls
- [SUGG-02] EF Core 8.0.x on net10.0 TFM — upgrade to EF Core 10
- [SUGG-03] `MicrochipBatch.Codes` has no size limit
- [SUGG-04] No `HasIndex` for `disease`, `microchip_code`, `animal_id` in EF model config
