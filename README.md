# PetRescue.NET — Slice 2: Microservices + Local Measurements

This is the microservice refactoring of slice 1. The same five scenarios, the same load profiles, the same measurement instrument, but a different deployment topology.

## What's different vs slice 1

| Aspect | Slice 1 (monolith) | Slice 2 (microservices) |
|---|---|---|
| Processes | 1 ASP.NET Core app | 4 ASP.NET Core apps (3 services + 1 gateway) |
| Database layout | 1 schema | 3 schemas in the same PostgreSQL instance |
| Inter-component calls | in-process method calls | HTTP between services |
| Gateway | none | YARP reverse proxy on :8080 |
| JMeter test plans | per-scenario (s1..s5.jmx) | same per-scenario plans — the gateway listens on the same :8080 |
| Sidecar | unchanged | unchanged |
| Measurement protocol | unchanged | unchanged |

## What this slice is designed to show

Two scenarios behave very differently in microservices because they cross service boundaries:

- **S1 (N+1 ORM)** now becomes a network N+1: Medical.Api fetches medical records, then for each row it makes an HTTP call to Animals.Api to fetch the animal's name. The baseline cost is amplified by network latency. The optimized version makes a single batch HTTP call.
- **S5 (Uncached aggregation)** needs cross-service data: Medical owns visit counts, Animals owns species. The aggregation requires fetching the species map over HTTP every time, unless cached.

The other three scenarios (S2, S3, S4) live entirely inside Animals.Api (S2, S4) or Medical.Api (S3) and only pay the gateway hop cost.

## Topology

```
              JMeter
                │
                ▼
         ┌──────────────┐
         │   Gateway    │  :8080 (YARP)
         └──────┬───────┘
       ┌────────┼────────┐
       ▼        ▼        ▼
   ┌────────┐ ┌────────┐ ┌──────────┐
   │Animals │ │Medical │ │ Adopters │
   │ :5101  │ │ :5102  │ │  :5103   │
   └────┬───┘ └─┬──┬───┘ └────┬─────┘
        │      │  │           │
        │      │  └──────► HTTP back to Animals (S1, S5)
        │      │
        └──────┴───────────┐
                           ▼
                  PostgreSQL :5432
                  schemas: animals, medical, adopters
```

## Prerequisites

Same as slice 1: .NET SDK 8+, Docker, Python 3.10+, JMeter 5.6+, `jq`, `psql`, `curl`.

## Quick start

```bash
docker compose up -d
PGPASSWORD=petrescue psql -h localhost -U petrescue -d petrescue -f sql/00_schema.sql
PGPASSWORD=petrescue psql -h localhost -U petrescue -d petrescue -f sql/01_seed.sql
bash scripts/prepare_data.sh

# sidecar
cd sidecar && python -m venv .venv && source .venv/bin/activate && pip install -r requirements.txt
python sidecar.py &

# all four services with baseline toggles
cd ../scripts && ./start_services.sh baseline

# the measurement sweep
./run_experiment.sh --runs 3 --configs baseline \
  --output ../results/microservices_baseline_$(date +%Y%m%d).csv

./stop_services.sh
./start_services.sh optimized
./run_experiment.sh --runs 3 --configs optimized \
  --output ../results/microservices_optimized_$(date +%Y%m%d).csv
```

See `docs/runbook.md` for the full step-by-step protocol.

## Project layout

```
petrescue-net-slice2/
├── src/
│   ├── PetRescue.Shared/         DTOs that travel between services
│   ├── PetRescue.Gateway/        YARP reverse proxy, port 8080
│   ├── PetRescue.Animals.Api/    Shelters + Animals, port 5101  (serves S2, S4)
│   ├── PetRescue.Medical.Api/    Medical records, port 5102      (serves S1, S3, S5)
│   └── PetRescue.Adopters.Api/   Adopters + Adoptions, port 5103 (not measured)
├── sidecar/                       CodeCarbon Python sidecar (same as slice 1)
├── sql/                           Three-schema DDL + index toggle scripts
├── jmeter/                        s1..s5.jmx — one plan per scenario, hits the gateway on :8080
├── scripts/                       Orchestrator + service start/stop helpers
└── docs/                          architecture.md, runbook.md, diagram.md
```

## What this slice does NOT do

- No AWS, no Terraform (slice 3)
- No statistics beyond raw mean (slice 5)
- No paper (slice 7)

The output is one tidy CSV in `results/microservices_*.csv` that slice 5 will join with the slice 1 monolith CSV and run statistical comparisons on.
