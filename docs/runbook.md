# Runbook: Slice 2 Local 3-run Measurement Experiment

This is the step-by-step protocol for slice 2 — same as slice 1 in spirit, but with four services instead of one. Total wall-clock time for the full sweep is again ~2.5 hours (5 scenarios × 2 configurations × 3 loads × 3 runs = 90 cells).

If you have not yet run slice 1, do that first. Slice 2's value comes from comparing its output to slice 1's. Without the slice 1 CSV, you have a microservice measurement with nothing to compare to.

---

## 0. Pre-flight checklist

Same as slice 1. Verify these are on PATH:

| Tool | Minimum version | Verify with |
|---|---|---|
| Docker + Compose | recent | `docker compose version` |
| .NET SDK | 8.0 | `dotnet --version` |
| Python | 3.10+ | `python3 --version` |
| Apache JMeter | 5.6+ | `jmeter -v` |
| `jq` | any | `jq --version` |
| `psql` client | 14+ | `psql --version` |
| `curl` | any | `curl --version` |

---

## 1. One-time setup

### 1.1 Postgres + Redis

```bash
cd /path/to/petrescue-net-slice2
docker compose up -d
docker compose ps      # both should show healthy
```

If you used slice 1 already, you may want to delete the slice 1 schema first:

```bash
PGPASSWORD=petrescue psql -h localhost -U petrescue -d petrescue \
  -c "DROP TABLE IF EXISTS public.adoptions, public.medical_records, public.adopters, public.animals, public.shelters CASCADE;"
```

### 1.2 Schema and seed (three schemas this time)

```bash
PGPASSWORD=petrescue psql -h localhost -U petrescue -d petrescue -f sql/00_schema.sql
PGPASSWORD=petrescue psql -h localhost -U petrescue -d petrescue -f sql/01_seed.sql

# Sanity check
PGPASSWORD=petrescue psql -h localhost -U petrescue -d petrescue -c "
  SELECT 'animals' AS schema, COUNT(*) FROM animals.animals
  UNION ALL SELECT 'shelters', COUNT(*) FROM animals.shelters
  UNION ALL SELECT 'medical', COUNT(*) FROM medical.medical_records
  UNION ALL SELECT 'adopters', COUNT(*) FROM adopters.adopters
  UNION ALL SELECT 'adoptions', COUNT(*) FROM adopters.adoptions;
"
```

Expected: 5000 animals, 50 shelters, 1000 medical records, 500 adopters, 200 adoptions.

### 1.3 Auxiliary data files

```bash
bash scripts/prepare_data.sh
ls -la /tmp/petrescue_*
```

Same as slice 1: `petrescue_microchips.txt` and `petrescue_s2_body.json` in `/tmp/`.

### 1.4 Sidecar virtualenv

```bash
cd sidecar
python3 -m venv .venv
source .venv/bin/activate
pip install -r requirements.txt
cd ..
```

---

## 2. The 3-terminal layout

Slice 2 is simpler to operate than slice 1's 4-terminal layout because `start_services.sh` runs all four .NET services in the background.

| Terminal | Job | Command |
|---|---|---|
| T1 | Docker monitor (optional) | `docker compose ps` |
| T2 | Sidecar | `cd sidecar && source .venv/bin/activate && python sidecar.py` |
| T3 | Service control + orchestrator | `cd scripts && ./start_services.sh ... && ./run_experiment.sh ...` |

Service logs go to `logs/<service>.log` and PIDs to `logs/<service>.pid`. If something goes wrong, `tail -100 logs/medical.log` is your first move.

---

## 3. The full measurement run

Two passes, one per configuration, same structure as slice 1.

### 3.1 Pass 1: Baseline (all anti-patterns active)

**Terminal 2:** Start the sidecar.

```bash
cd sidecar
source .venv/bin/activate
python sidecar.py
# expect: Running on http://127.0.0.1:5055
```

**Terminal 3:** Drop the S3 index, start all four services in baseline mode, kick off the orchestrator.

```bash
cd scripts

PGPASSWORD=petrescue psql -h localhost -U petrescue -d petrescue -f ../sql/02_index_drop.sql

./start_services.sh baseline
# expect: all four services come up healthy with all toggles=false
```

You should see at the end:

```
[start_services] all services up. Toggles seen by services:
  gateway:  {"service":"gateway","status":"ok"}
  animals:  {"S1_Optimized":false,"S2_Optimized":false,"S4_Optimized":false}
  medical:  {"S1_Optimized":false,"S3_Optimized":false,"S5_Optimized":false}
  adopters: {"service":"adopters","status":"ok"}
```

If any service didn't come up, check `logs/`. Most common: schema not applied (you'll see `relation "animals.animals" does not exist`).

Now run the orchestrator:

```bash
./run_experiment.sh \
  --runs 3 \
  --configs baseline \
  --output ../results/microservices_baseline_$(date +%Y%m%d_%H%M%S).csv
```

**45 cells, ~1h15.** Watch for the first cell's result line — `requests_total`, `errors`, `p95_ms`, `co2_per_req_mg`. If `errors` is non-zero on the first cell, stop immediately and investigate. Microservice errors are almost always:

- Service-to-service connection refused — usually means Animals.Api crashed or never started. Check `logs/animals.log`.
- HTTP 504 from gateway — downstream service is responding too slowly. Check `logs/medical.log` for stack traces.
- HTTP 502 — YARP couldn't reach the downstream cluster. Check the cluster `Address` in `appsettings.json` and the actual port the service is on.

### 3.2 Pass 2: Optimized

```bash
./stop_services.sh

PGPASSWORD=petrescue psql -h localhost -U petrescue -d petrescue -f ../sql/02_index_apply.sql

./start_services.sh optimized
# expect: all toggles=true
```

Verify:

```bash
curl -s http://localhost:8080/health | jq    # gateway only reports its own status
curl -s http://localhost:5101/health | jq    # animals: all toggles true
curl -s http://localhost:5102/health | jq    # medical: all toggles true
```

Run the orchestrator:

```bash
./run_experiment.sh \
  --runs 3 \
  --configs optimized \
  --output ../results/microservices_optimized_$(date +%Y%m%d_%H%M%S).csv
```

Another ~1h15.

### 3.3 Combine the CSVs

```bash
cd ../results
head -1 microservices_baseline_*.csv > microservices_combined_$(date +%Y%m%d).csv
tail -n +2 -q microservices_baseline_*.csv microservices_optimized_*.csv \
  >> microservices_combined_$(date +%Y%m%d).csv
wc -l microservices_combined_*.csv     # should be 91 lines
```

### 3.4 Stop everything

```bash
cd ../scripts
./stop_services.sh
# in terminal 2: Ctrl-C the sidecar
```

---

## 4. Smoke test (validate the pipeline in 3 minutes)

Before committing to the full sweep, run one cell end-to-end.

```bash
# Make sure baseline services are up and the sidecar is running
./start_services.sh baseline

cd /path/to/petrescue-net-slice2/scripts
./run_experiment.sh \
  --runs 1 \
  --scenarios s5 \
  --configs baseline \
  --loads 10 \
  --warmup-s 5 \
  --measure-s 15 \
  --cooldown-s 5 \
  --output /tmp/smoke_microservices.csv

cat /tmp/smoke_microservices.csv
```

Expected: 2 lines (header + 1 data row). `requests_total > 0`, `errors = 0`, `co2_per_req_mg > 0`.

For S5 specifically, watch the row's `co2_per_req_mg` — if microservices are working correctly it should be **noticeably higher than slice 1's S5 baseline at the same load**. That's because S5 now fetches the species map from Animals.Api over HTTP every request. If you see roughly equal numbers between monolith and microservices, the cross-service call isn't happening — most likely Medical.Api couldn't reach Animals.Api and silently fell back to an empty species map. Check `logs/medical.log` for `HttpRequestException`.

---

## 5. Sanity check before trusting the data

Run this against your combined CSV before moving to slice 5:

```bash
python3 - <<'EOF'
import csv, statistics as s
from collections import defaultdict

groups = defaultdict(list)
with open("results/microservices_combined_20260516.csv") as f:   # adjust filename
    for r in csv.DictReader(f):
        key = (r["scenario"], r["config"], r["users"])
        groups[key].append(float(r["co2_per_req_mg"]))

print(f"{'scen':<5} {'config':<10} {'users':<6} {'mean_mg':>9} {'sd_mg':>9} {'cv':>6}")
for k, vs in sorted(groups.items()):
    if len(vs) < 2: continue
    m = s.mean(vs); sd = s.stdev(vs)
    cv = sd/m if m else 0
    flag = " ⚠" if cv > 0.30 else ""
    print(f"{k[0]:<5} {k[1]:<10} {k[2]:<6} {m:>9.3f} {sd:>9.3f} {cv:>6.1%}{flag}")
EOF
```

**Interpretation:**

- CV < 15% in most cells → publishable as-is
- CV in 15-30% range → marginal; consider bumping N to 5 or 10
- CV > 30% in many cells → noise dominates; you must increase N before drawing conclusions

Common cause of high variance in microservices specifically: garbage collection in one of the .NET services hitting at unpredictable times. The 30-second warm-up usually mitigates this; if it doesn't, increase warm-up to 60s.

---

## 6. What you have at the end

Two CSVs:

1. `results/microservices_combined_*.csv` — slice 2 output (90 rows)
2. `results/local_combined_*.csv` — slice 1 output (from earlier)

These are the inputs to slice 5's statistical analysis. The two CSVs share the schema, so they concatenate or join trivially. Slice 5 will produce mean ± SD per cell, then run Mann-Whitney U tests with Cliff's delta to compare microservices vs monolith on every scenario × configuration × load combination.

---

## 7. Common pitfalls specific to slice 2

| Symptom | Likely cause | Fix |
|---|---|---|
| `start_services.sh` reports `[TIMEOUT]` for one service | That service crashed during startup — most often a DB schema/connection issue | `tail -50 logs/<service>.log`; usually a missing schema or wrong port |
| HTTP 502 from gateway during a test | Downstream service died mid-run | Check `logs/<service>.log` for OOM or unhandled exception |
| S1 microservice baseline is suspiciously close to monolith S1 baseline | Lazy loading proxies not enabled on the EF Core context, OR Medical isn't actually calling Animals (silent fallback) | Check `logs/medical.log` for `HttpRequestException`; if none, verify Animals client is registered in DI |
| S5 returns empty stats | Medical can't reach Animals.Api or Redis | `curl http://localhost:5101/internal/animals/species-map \| jq` should return a populated dictionary |
| Tracker `409: tracker already running` | Previous run interrupted | `curl -X POST http://localhost:5055/stop`, then continue |
| `[cell] requests_total=0` | JMeter cannot reach the gateway | `curl http://localhost:8080/health` should work; if not, gateway didn't start |
| Wildly varying p99 between cells (CV > 50%) | Background load on the host, or 4 services competing for too little CPU | Close other apps; if it persists, this is the "slice 2 is more sensitive to host load" finding — disclose it in the paper |
| `pkill -f "PetRescue\."` doesn't kill all services | Some processes ignore SIGTERM | `pkill -9 -f "PetRescue\."` as a last resort, but check logs first to understand why |

---

## 8. The numbers to watch for in your data

After the smoke test and a few cells of the real sweep, you should see qualitative patterns. If you don't, something is wrong:

- **S1 microservice baseline at 80 users should be much worse than monolith S1 baseline at 80 users**, by a factor of 2-10×. If they're comparable, the cross-service HTTP isn't happening.
- **S1 microservice optimized should be much better than its baseline**, by 50-200×. The batch call replaces N calls with 1.
- **S2, S3, S4 numbers should be slice 1 + a small constant** (the gateway hop adds maybe 1-5 ms per request). If they're dramatically different, investigate.
- **S5 microservice baseline should be worse than monolith S5 baseline**, because of the species-map HTTP call. The optimized version with Redis should be close to slice 1's optimized version.
- **Error rates should remain at 0% for the load levels you chose.** If you see errors, the topology is broken somewhere.

If the qualitative pattern is wrong, the quantitative measurements are not useful no matter how many runs you do. Validate the smoke test gives sensible-looking numbers before you commit to the full sweep.
