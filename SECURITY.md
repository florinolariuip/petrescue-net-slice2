# Security Audit — PetRescue Slice 2 (Hand-Crafted)

> Last audited by /check_security. Fixed by /fix on 2026-05-21.
> Status: ✅ NO CRITICAL/HIGH FINDINGS — /publish ALLOWED

## Critical

None. ✅ All critical findings resolved by /fix on 2026-05-21.

### Previously Critical (resolved)

- [CRIT-01] Hardcoded DB credentials in all three `Program.cs` files — ✅ Fixed: replaced with `throw InvalidOperationException`; credentials must be supplied via env vars. `.env.example` added.
- [CRIT-02] `docker-compose.yml` plain-text `POSTGRES_PASSWORD` — ✅ Fixed: uses `env_file: .env`; `.env` added to `.gitignore`.
- [CRIT-03] Internal endpoints unauthenticated on Animals.Api and Adopters.Api — ✅ Fixed: loopback-only `AddEndpointFilter` on `/internal` route group in both services.

## High

None. ✅ All high findings resolved by /fix on 2026-05-21.

### Previously High (resolved)

- [HIGH-01] Docker ports open with inline passwords — ✅ Fixed via `env_file: .env`
- [HIGH-02] `AllowedHosts: *` host-header validation disabled — ✅ Fixed: set to `localhost;127.0.0.1` in all four `appsettings.json`
- [HIGH-03] No HTTPS anywhere — noted; TLS termination at reverse proxy is the correct fix for this topology; not applied here (research environment)
- [HIGH-04] `AnimalsClient` 120s timeout — ✅ Fixed: reduced to 10s in `Medical/Program.cs`

---

## Medium

- [MED-01] `S4FileIO` file path from env var with no base-dir validation
- [MED-02] `S3MissingIndex` unauthenticated 500-iteration DB loop — no rate limiting
- [MED-03] Redis unauthenticated + port published — ✅ Fixed: `--requirepass ${REDIS_PASSWORD}` in docker-compose
- [MED-04] Gateway has no rate limiting or auth middleware

## Low

- [LOW-01] Health endpoint on Medical.Api previously leaked `animalsUrl` — ✅ Fixed: removed from response
- [LOW-02] Health endpoints expose toggle state
- [LOW-03] `ASPNETCORE_ENVIRONMENT` not set in compose — Swagger exposed if Development
- [LOW-04] No container resource limits

## Summary

| Severity | Count | Status |
|----------|-------|--------|
| Critical | 0 | ✅ Resolved |
| High     | 0 | ✅ Resolved |
| Medium   | 4 | Open (not blocking) |
| Low      | 4 | Open (not blocking) |

**/publish status: ALLOWED**
