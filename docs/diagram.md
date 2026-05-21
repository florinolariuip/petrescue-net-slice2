# Slice 2 System Layout

```
                          ┌──────────────────────────────┐
                          │  Orchestrator (bash)         │
                          │  scripts/run_experiment.sh   │
                          └──────────────┬───────────────┘
                                         │
              ┌──────────────────────────┼──────────────────────────┐
              │                          │                          │
              ▼                          ▼                          ▼
   ┌──────────────────┐       ┌──────────────────┐       ┌──────────────────┐
   │   JMeter         │       │  CodeCarbon      │       │  Postgres + Redis│
   │   s1..s5.jmx     │──HTTP─▶  Sidecar (Flask) │       │  Docker compose  │
   │   (load gen.)    │       │  /start /stop    │       │  schemas:        │
   └────────┬─────────┘       └────────┬─────────┘       │  animals, medical│
            │                          │                  │  adopters        │
            │                          ▼                  └────────┬─────────┘
            ▼              host-level emissions                    ▲
   ┌──────────────────────────────────────────────────────────────────────────┐
   │                       Gateway (YARP)  :8080                              │
   │   /api/s1/*  →  medical                                                  │
   │   /api/s2/*  →  animals                                                  │
   │   /api/s3/*  →  medical                                                  │
   │   /api/s4/*  →  animals                                                  │
   │   /api/s5/*  →  medical                                                  │
   └─────────────────────────┬────────────────────────────────────────────────┘
                             │
       ┌─────────────────────┼────────────────────────────┐
       ▼                     ▼                            ▼
┌───────────────────┐ ┌───────────────────┐      ┌───────────────────┐
│ Animals.Api :5101 │ │ Medical.Api :5102 │      │ Adopters.Api      │
│                   │ │                   │      │ :5103 (idle)      │
│ S2 hashset/list   │ │ S1 (calls Animals)│      │                   │
│ S4 readlines/mmap │ │ S3 (DB)           │      │                   │
│                   │ │ S5 (calls Animals,│      │                   │
│ /internal/animals/│◀│  + Redis cache)   │      │                   │
│   - by-id         │ │                   │      │                   │
│   - by-ids        │ │                   │      │                   │
│   - species-map   │ │                   │      │                   │
└───────────────────┘ └───────────────────┘      └───────────────────┘

Inter-service traffic (the architectural change that costs the most):
  - S1 baseline:    Medical.Api hits Animals.Api once per medical record (N HTTP calls)
  - S1 optimized:   Medical.Api hits Animals.Api once with a batch (1 HTTP call)
  - S5 baseline:    Medical.Api fetches the full species map from Animals.Api every request
  - S5 optimized:   first request fetches, subsequent 60s served from Redis cache
```

## Process and port summary

| Process | Port | Role |
|---|---|---|
| Gateway | 8080 | Single external ingress |
| Animals.Api | 5101 | Shelters and animals, internal lookups for Medical |
| Medical.Api | 5102 | Medical records, calls Animals for cross-service data |
| Adopters.Api | 5103 | Adopters and adoptions (idle during measurements, completes topology) |
| Sidecar | 5055 | CodeCarbon HTTP control plane (`/start`, `/stop`) |
| Postgres | 5432 | Three schemas: animals, medical, adopters |
| Redis | 6379 | S5 optimization cache |

## Concurrency considerations

The four .NET services + sidecar + Postgres + Redis means seven processes contend for CPU and memory on the host. This is intentional and is part of what the carbon measurement captures. The realistic enterprise pattern has all of these running together, and the comparison to the monolith should reflect that reality.
