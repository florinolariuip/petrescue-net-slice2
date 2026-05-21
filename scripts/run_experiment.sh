#!/usr/bin/env bash
# scripts/run_experiment.sh
#
# Slice 2 orchestrator. Same protocol as slice 1, four services instead of one.
#
# Topology: JMeter -> Gateway(8080) -> {Animals(5101), Medical(5102), Adopters(5103)} -> Postgres + Redis
#
# Each scenario has its own JMX file in ../jmeter/{s1,s2,s3,s4,s5}.jmx
#
# Default matrix:
#   scenarios:      s1 s2 s3 s4 s5
#   configurations: baseline optimized
#   load_levels:    10 50 80
#   repeats:        3
#
# Produces one CSV: timestamp_utc, scenario, config, users, run, duration_s,
#                   requests_total, errors, p50_ms, p95_ms, p99_ms, throughput_rps,
#                   energy_kwh, co2_kg, co2_per_req_mg

set -euo pipefail

# ---------- defaults --------------------------------------------------------
RUNS=3
SCENARIOS=(s1 s2 s3 s4 s5)
CONFIGS=(baseline optimized)
LOADS=(10 50 80)
WARMUP_S=30
MEASURE_S=60
COOLDOWN_S=60
GATEWAY_URL="${GATEWAY_URL:-http://localhost:8080}"
ANIMALS_URL="${ANIMALS_URL:-http://localhost:5101}"
MEDICAL_URL="${MEDICAL_URL:-http://localhost:5102}"
ADOPTERS_URL="${ADOPTERS_URL:-http://localhost:5103}"
SIDECAR_URL="${SIDECAR_URL:-http://localhost:5055}"
RESULTS_DIR="${RESULTS_DIR:-$(pwd)/results}"
JMETER_BIN="${JMETER_BIN:-jmeter}"
JMETER_DIR="${JMETER_DIR:-$(pwd)/../jmeter}"
OUTPUT_CSV=""

# ---------- parse args ------------------------------------------------------
while [[ $# -gt 0 ]]; do
    case "$1" in
        --runs) RUNS="$2"; shift 2 ;;
        --output) OUTPUT_CSV="$2"; shift 2 ;;
        --scenarios) IFS=, read -r -a SCENARIOS <<< "$2"; shift 2 ;;
        --loads) IFS=, read -r -a LOADS <<< "$2"; shift 2 ;;
        --configs) IFS=, read -r -a CONFIGS <<< "$2"; shift 2 ;;
        --measure-s) MEASURE_S="$2"; shift 2 ;;
        --warmup-s) WARMUP_S="$2"; shift 2 ;;
        --cooldown-s) COOLDOWN_S="$2"; shift 2 ;;
        --gateway-url) GATEWAY_URL="$2"; shift 2 ;;
        --sidecar-url) SIDECAR_URL="$2"; shift 2 ;;
        --jmeter-dir) JMETER_DIR="$2"; shift 2 ;;
        -h|--help) sed -n '1,30p' "$0"; exit 0 ;;
        *) echo "Unknown arg: $1"; exit 1 ;;
    esac
done

mkdir -p "$RESULTS_DIR"
[[ -z "$OUTPUT_CSV" ]] && OUTPUT_CSV="$RESULTS_DIR/microservices_$(date +%Y%m%d_%H%M%S).csv"
JTL_DIR="$RESULTS_DIR/jtl_$(date +%Y%m%d_%H%M%S)"
mkdir -p "$JTL_DIR"

# ---------- preflight -------------------------------------------------------
echo "[orchestrator] preflight..."
command -v "$JMETER_BIN" >/dev/null || { echo "jmeter not found"; exit 2; }
command -v jq            >/dev/null || { echo "jq not found"; exit 2; }
command -v curl          >/dev/null || { echo "curl not found"; exit 2; }

# All four services + sidecar must be reachable.
for url in "$GATEWAY_URL" "$ANIMALS_URL" "$MEDICAL_URL" "$ADOPTERS_URL" "$SIDECAR_URL"; do
    curl -sf "$url/health" >/dev/null || { echo "Service not reachable: $url"; exit 2; }
done

# Each requested scenario must have a matching JMX file.
for s in "${SCENARIOS[@]}"; do
    plan="$JMETER_DIR/${s}.jmx"
    [[ -f "$plan" ]] || { echo "JMX file not found for scenario $s: $plan"; exit 2; }
done

echo "[orchestrator] all health checks OK"
echo "[orchestrator] output CSV:  $OUTPUT_CSV"
echo "[orchestrator] gateway:     $GATEWAY_URL"
echo "[orchestrator] jmeter dir:  $JMETER_DIR"
echo "[orchestrator] scenarios:   ${SCENARIOS[*]}"
echo "[orchestrator] configs:     ${CONFIGS[*]}"
echo "[orchestrator] loads:       ${LOADS[*]}"
echo "[orchestrator] repeats:     $RUNS"

echo "timestamp_utc,scenario,config,users,run,duration_s,requests_total,errors,p50_ms,p95_ms,p99_ms,throughput_rps,energy_kwh,co2_kg,co2_per_req_mg" > "$OUTPUT_CSV"

# ---------- helpers ---------------------------------------------------------
apply_config_for_scenario() {
    local scenario="$1" config="$2"
    if [[ "$scenario" == "s3" ]]; then
        if [[ "$config" == "optimized" ]]; then
            PGPASSWORD=petrescue psql -h localhost -p 5434 -U petrescue -d petrescue -q \
                -f "$(dirname "$0")/../sql/02_index_apply.sql" >/dev/null
        else
            PGPASSWORD=petrescue psql -h localhost -p 5434 -U petrescue -d petrescue -q \
                -f "$(dirname "$0")/../sql/02_index_drop.sql" >/dev/null
        fi
    fi
}

compute_percentiles_from_jtl() {
    local jtl="$1" duration_s="$2"
    python3 - <<EOF
import csv, sys
rows = []; errors = 0
with open("$jtl", newline="") as f:
    for r in csv.DictReader(f):
        try: rows.append(float(r["elapsed"]))
        except: continue
        if r.get("success","true") != "true": errors += 1
total = len(rows)
if total == 0:
    print("0,0,0,0,0,0"); sys.exit(0)
rs = sorted(rows)
def pct(p):
    k = max(0, min(total-1, int(round(p/100.0 * (total-1)))))
    return rs[k]
p50, p95, p99 = pct(50), pct(95), pct(99)
tp = total / $duration_s if $duration_s > 0 else 0.0
print(f"{total},{errors},{p50:.1f},{p95:.1f},{p99:.1f},{tp:.3f}")
EOF
}

run_one_cell() {
    local scenario="$1" config="$2" users="$3" run="$4"
    local cell="${scenario}_${config}_${users}u_r${run}"
    local jtl="$JTL_DIR/${cell}.jtl"
    local exp_name="$cell"
    local plan="$JMETER_DIR/${scenario}.jmx"

    echo ""
    echo "============================================================"
    echo "[cell] scenario=$scenario config=$config users=$users run=$run"
    echo "       plan=$(basename "$plan")"
    echo "============================================================"

    echo "[cell] warm-up ${WARMUP_S}s..."
    "$JMETER_BIN" -n -t "$plan" \
        -Jusers=3 -JrampUp=1 -Jduration="$WARMUP_S" \
        -JbaseUrl="$GATEWAY_URL" -JresultFile="/tmp/petrescue_warmup.jtl" \
        > "$JTL_DIR/${cell}_warmup.log" 2>&1

    echo "[cell] starting tracker..."
    curl -sf -X POST "$SIDECAR_URL/start" -H 'Content-Type: application/json' \
        -d "{\"experiment_name\":\"$exp_name\"}" > /dev/null
    local started_at_utc; started_at_utc=$(date -u +%Y-%m-%dT%H:%M:%SZ)

    echo "[cell] measuring ${MEASURE_S}s at $users users..."
    "$JMETER_BIN" -n -t "$plan" \
        -Jusers="$users" -JrampUp=5 -Jduration="$MEASURE_S" \
        -JbaseUrl="$GATEWAY_URL" -JresultFile="$jtl" \
        > "$JTL_DIR/${cell}.log" 2>&1

    echo "[cell] stopping tracker..."
    local stop_response emissions_kg
    stop_response=$(curl -sf -X POST "$SIDECAR_URL/stop")
    emissions_kg=$(echo "$stop_response" | jq -r '.emissions_kg // 0')

    local cc_csv="$(dirname "$0")/../sidecar/emissions/${exp_name}.csv"
    local duration_s energy_kwh co2_kg
    if [[ -f "$cc_csv" ]]; then
        read duration_s energy_kwh co2_kg < <(python3 - <<EOF
import csv
with open("$cc_csv") as f: rows = list(csv.DictReader(f))
if not rows: print("0 0 0"); raise SystemExit
last = rows[-1]
print(last.get("duration","0"), last.get("energy_consumed","0"), last.get("emissions","0"))
EOF
        )
    else
        duration_s=0; energy_kwh=0; co2_kg="$emissions_kg"
    fi

    local stats; stats=$(compute_percentiles_from_jtl "$jtl" "$duration_s")
    local requests_total errors p50_ms p95_ms p99_ms throughput_rps
    IFS=',' read -r requests_total errors p50_ms p95_ms p99_ms throughput_rps <<< "$stats"

    local co2_per_req_mg
    co2_per_req_mg=$(python3 -c "print(f'{(float($co2_kg) * 1e6 / max(int($requests_total),1)):.4f}')")

    echo "$started_at_utc,$scenario,$config,$users,$run,$duration_s,$requests_total,$errors,$p50_ms,$p95_ms,$p99_ms,$throughput_rps,$energy_kwh,$co2_kg,$co2_per_req_mg" >> "$OUTPUT_CSV"

    echo "[cell] result: requests=$requests_total errors=$errors p95=${p95_ms}ms throughput=${throughput_rps}rps co2=${co2_kg}kg co2/req=${co2_per_req_mg}mg"
    echo "[cell] cool-down ${COOLDOWN_S}s..."
    sleep "$COOLDOWN_S"
}

# ---------- run the matrix --------------------------------------------------
declare -a CELLS
for s in "${SCENARIOS[@]}"; do
    for c in "${CONFIGS[@]}"; do
        for u in "${LOADS[@]}"; do
            for r in $(seq 1 "$RUNS"); do
                CELLS+=("$s|$c|$u|$r")
            done
        done
    done
done
echo "[orchestrator] total cells: ${#CELLS[@]}"

# Randomize cell order with fixed seed.
CELLS_SHUFFLED=$(printf "%s\n" "${CELLS[@]}" | awk 'BEGIN{srand(42)} {print rand() "\t" $0}' | sort -k1,1 | cut -f2-)

while IFS='|' read -r scenario config users run; do
    [[ -z "$scenario" ]] && continue
    apply_config_for_scenario "$scenario" "$config"
    run_one_cell "$scenario" "$config" "$users" "$run"
done <<< "$CELLS_SHUFFLED"

echo ""
echo "[orchestrator] complete. results: $OUTPUT_CSV"
echo "[orchestrator] cells written: $(($(wc -l < "$OUTPUT_CSV") - 1))"
