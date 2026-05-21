# PetRescue.NET Slice 2 — Architecture and Measurement Protocol

This document explains how the microservice version is laid out, what it measures, and why each design decision was made. It is the source you will draw on for Section III of the INISTA paper when comparing the monolith and microservice configurations.

## 1. Why a microservice topology at all

The Olariu et al. paper reports a 15% latency improvement and a 29% emissions reduction when comparing a monolith (20 worker threads) to a microservices deployment (35 threads across a gateway and 3 APIs). That result was obtained on a synthetic benchmark in isolation. Our paper holistically validates whether the same conclusion holds when the workload is real, when the scenarios are five well-known anti-patterns running inside a representative enterprise application, and when the deployment is on a constrained cloud tier.

Slice 2 produces the **microservice arm** of that comparison. Slice 1 already produced the monolith arm. Slice 5 will compare them statistically.

## 2. The comparability principle

The single most important methodological constraint of this slice is that **only the deployment topology changes** between slice 1 and slice 2. Everything else is held constant:

- Same business logic in each scenario
- Same data model (same five tables)
- Same PostgreSQL instance, same Redis instance
- Same JMeter test plans (one per scenario, s1..s5.jmx)
- Same load levels (10, 50, 80 concurrent users)
- Same warm-up / measurement / cool-down windows
- Same CodeCarbon sidecar
- Same orchestrator structure

What changes:

- The 1 process becomes 4 (Gateway + Animals + Medical + Adopters)
- The 1 default schema becomes 3 schemas (animals, medical, adopters)
- In-process method calls become HTTP calls
- The gateway adds one extra hop on every request

Anything else is contamination. A reviewer who finds an unexplained difference (e.g., a different EF Core version, a different connection-pool size) can throw out the comparison. The slice 2 codebase reuses the slice 1 NuGet package versions, the slice 1 entity definitions where applicable, and the slice 1 per-scenario JMeter plans verbatim.

## 3. Decomposition

Four projects, mirroring the Olariu et al. "gateway + 3 APIs" topology:

| Project | Owns | Endpoints | Port |
|---|---|---|---|
| `PetRescue.Gateway` | nothing | reverse proxy only | 8080 |
| `PetRescue.Animals.Api` | shelters, animals | S2, S4, plus internal lookups consumed by Medical | 5101 |
| `PetRescue.Medical.Api` | medical records | S1, S3, S5 | 5102 |
| `PetRescue.Adopters.Api` | adopters, adoptions | not measured, completes the topology | 5103 |

### Why this split

Each service owns a single bounded context. Medical depends on Animals through a documented HTTP API (`/internal/animals/...`), not through a shared database table. This is the textbook microservice ownership model. The reviewer-defensible justification is: "the bounded contexts are: a shelter's animals, the medical history of those animals, and the people who adopt them. Each maps to one service."

### Why Adopters even exists if it isn't measured

To preserve realism. A real shelter management system has adoptions. Removing the service entirely would make the topology look artificial. Keeping it idle costs ~80 MB of RAM and approximately zero CPU during the measurement windows, so the carbon contribution is negligible. The base topology stays representative.

## 4. The database choice: shared PostgreSQL, separate schemas

This is the decision that most directly preserves comparability with the monolith. The two alternatives we rejected:

- **Database-per-service (3 PG instances).** Tripling the database-tier process count would add real, non-trivial energy to the microservice configuration. The comparison would no longer isolate the architectural variable; it would mix in "running three Postgres instances".
- **Database-per-service (3 logical DBs in 1 instance).** Marginally cleaner than 3 instances, but introduces a separate connection pool per service per DB. Slightly more complex, not enough benefit.

The chosen approach — three schemas in one PostgreSQL instance — preserves the data-tier footprint exactly. The schemas enforce bounded-context ownership at the code level (each service's `DbContext` calls `HasDefaultSchema("...")` and uses `Search Path` in its connection string), but the database process is shared.

There are no foreign keys across schemas. `medical.medical_records.animal_id` is just an integer with no FK constraint pointing at `animals.animals.id`. This is the same physical denormalization a real microservice system would adopt; it's why we have to fetch the animal's name over HTTP rather than via a SQL JOIN.

The defensible review answer for "isn't this anti-pattern in microservices?": **"yes, sharing a database physical instance is a partial deviation from textbook microservices. We made this concession to isolate the architectural variable — process topology and inter-service communication — from the data-tier variable. Both topologies use one PostgreSQL instance; the comparison is therefore on architecture alone."**

## 5. Inter-service communication: synchronous HTTP only

YARP routes external HTTP from the gateway to the appropriate downstream service. Medical.Api calls Animals.Api via a typed `HttpClient` registered with `AddHttpClient<AnimalsClient>(...)`. No message broker, no RabbitMQ, no Kafka.

This is again about comparability. Adding async messaging would:

- Add another infrastructure process (the broker)
- Add new latency characteristics (queue depth, redelivery, ack timing)
- Change the carbon attribution problem (is broker energy counted toward the workload?)
- Force divergent code paths (commands via queue, queries via HTTP)

Sync-HTTP keeps the comparison axis clean: monolith uses in-process calls, microservices use HTTP. That's the single delta.

## 6. What each scenario measures in microservices

This is where the slice 2 design exposes findings not visible in slice 1.

### S1 — N+1 ORM, now amplified by network

In the monolith, S1 issues one in-process EF Core query per medical record to fetch the animal name. The cost is hundreds of database round-trips inside one process. In microservices, each lazy load becomes an HTTP call to `http://localhost:5101/internal/animals/{id}`. The cost is hundreds of HTTP round-trips, each with TCP overhead and JSON serialization.

This is expected to be the most dramatic cost difference between the two configurations. The optimized version in microservices makes a single batch HTTP call to `/internal/animals?ids=1,2,3,...` — one round-trip instead of N.

### S2 — Algorithmic complexity, plus one gateway hop

S2 runs entirely inside Animals.Api. The microservice version pays one extra hop (gateway → animals) per request but the work is the same. The expected delta vs monolith is small and roughly constant (per-request gateway overhead).

### S3 — Missing index, plus one gateway hop

S3 runs entirely inside Medical.Api, hitting the medical schema. Same DB cost as the monolith, plus the gateway hop.

### S4 — File I/O, plus one gateway hop

S4 runs entirely inside Animals.Api. The file is on the local filesystem (same as in the monolith). Same I/O cost plus the gateway hop.

### S5 — Uncached aggregation, plus cross-service data fetch

In the monolith, the GROUP BY happens in PostgreSQL via a single JOIN. In microservices, Medical owns visit counts but Animals owns species. The aggregation requires asking Animals.Api for the full species map (`/internal/animals/species-map`) every request, then computing the aggregation in-memory in Medical.

This is the second scenario where microservices structurally make the anti-pattern more expensive. The optimized version caches the joined result in Redis with a 60-second sliding TTL.

## 7. The measurement protocol (same as slice 1)

For each cell (scenario × configuration × load × run):

1. **Warm-up phase, 30 seconds, discarded.** JMeter drives 3 users at the gateway. Lets the JIT, connection pools, and TCP slow-start settle. CodeCarbon is not running.
2. **Measurement phase, 60 seconds, recorded.** CodeCarbon tracker started immediately before, stopped immediately after. Whole-host measurement mode (machine, not per-process), because the four .NET processes plus PostgreSQL plus Redis all contribute to the carbon footprint of this configuration.
3. **Cool-down phase, 60 seconds, idle.**
4. **Cell order is randomized** with a fixed `srand(42)`, so thermal drift and background load become random noise that the standard deviation captures rather than systematic bias.

The tracker is the same Python sidecar from slice 1. It is intentionally language-agnostic.

## 8. What the output CSV looks like

Identical schema to slice 1, by design. One row per cell:

```
timestamp_utc, scenario, config, users, run, duration_s,
requests_total, errors,
p50_ms, p95_ms, p99_ms, throughput_rps,
energy_kwh, co2_kg, co2_per_req_mg
```

When slice 5 runs the statistics, it will read both CSVs into a single dataframe, add a `topology` column (monolith | microservices) and perform the comparison. The schema being identical is what makes that join trivial.

## 9. Toggling configurations

The same `OPTIMIZE_*` environment variables drive both topologies. The `start_services.sh baseline|optimized` helper sets or unsets them all consistently, then launches the four services. The S3 toggle is at the database layer and is applied by `02_index_apply.sql` / `02_index_drop.sql`, the same as in slice 1.

## 10. Threats to validity specific to slice 2

In addition to the slice 1 threats (TDP fallback, single-machine measurements, etc.), slice 2 introduces three new ones, all of which need explicit disclosure in the paper:

- **Localhost vs network reality.** Inter-service HTTP runs over the loopback interface. Real cloud microservices traverse the VPC. Slice 4 will re-measure on AWS, which will produce more realistic inter-service latency. Slice 2 results should be read as a lower bound on the microservice cost.
- **YARP overhead is part of the measurement.** The gateway is a real process consuming real CPU and real memory. Its overhead is *included* in the microservice numbers, which is correct — that's the realistic cost of choosing this topology. We do not measure the gateway in isolation.
- **Process count vs measurement granularity.** CodeCarbon in whole-host mode attributes all CPU to the host. We cannot, from this data alone, tell which service consumed which fraction of the energy. That's an inherent limitation of process-blind measurement, not of our protocol. The paper should report total host energy, not attempt to attribute it per service.

## 11. What you have at the end of slice 2

- A microservice version of the same five scenarios, with toggleable optimizations
- A CSV that, joined with slice 1's, lets you compare monolith vs microservices on identical workload axes
- A defensible methodology section ready to paste into the paper
