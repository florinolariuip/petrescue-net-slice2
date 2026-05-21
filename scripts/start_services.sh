#!/usr/bin/env bash
# scripts/start_services.sh
#
# Starts all four services in the background with the given configuration.
# Use stop_services.sh to terminate them cleanly.
#
# Usage:
#   ./start_services.sh baseline      # all OPTIMIZE_* unset
#   ./start_services.sh optimized     # all OPTIMIZE_* set
#
# Logs go to logs/<service>.log. PIDs to logs/<service>.pid.

set -euo pipefail

CONFIG="${1:-baseline}"
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
LOGS="$ROOT/logs"
mkdir -p "$LOGS"

export PETRESCUE_REDIS="${PETRESCUE_REDIS:-localhost:6380}"
PG_BASE="${PETRESCUE_PG_BASE:-Host=localhost;Port=5434;Database=petrescue;Username=petrescue;Password=petrescue;Pooling=true;Maximum Pool Size=200}"

if [[ "$CONFIG" == "optimized" ]]; then
    export OPTIMIZE_S1_EAGER=1
    export OPTIMIZE_S2_HASHSET=1
    export OPTIMIZE_S3_INDEX=1
    export OPTIMIZE_S4_MMAP=1
    export OPTIMIZE_S5_CACHE=1
elif [[ "$CONFIG" == "baseline" ]]; then
    unset OPTIMIZE_S1_EAGER OPTIMIZE_S2_HASHSET OPTIMIZE_S3_INDEX OPTIMIZE_S4_MMAP OPTIMIZE_S5_CACHE
else
    echo "usage: $0 [baseline|optimized]"; exit 1
fi

echo "[start_services] config=$CONFIG"

start_one() {
    local name="$1" path="$2" pg_conn="$3"
    local logfile="$LOGS/${name}.log"
    local pidfile="$LOGS/${name}.pid"
    echo "[start_services] launching $name from $path"
    (cd "$path" && PETRESCUE_PG="$pg_conn" nohup dotnet run -c Release > "$logfile" 2>&1 &
     echo $! > "$pidfile")
    sleep 1
}

# Order matters: dependencies before consumers.
# 1. Adopters (independent)
# 2. Animals (independent, consumed by Medical)
# 3. Medical (depends on Animals)
# 4. Gateway (routes to all)
start_one "adopters" "$ROOT/src/PetRescue.Adopters.Api" "$PG_BASE;Search Path=adopters,public"
start_one "animals"  "$ROOT/src/PetRescue.Animals.Api"  "$PG_BASE;Search Path=animals,public"
sleep 3   # let animals warm before medical starts hitting it
start_one "medical"  "$ROOT/src/PetRescue.Medical.Api"  "$PG_BASE;Search Path=medical,public"
sleep 2
start_one "gateway"  "$ROOT/src/PetRescue.Gateway"      ""

echo "[start_services] waiting for health endpoints..."
for url in http://localhost:5103 http://localhost:5101 http://localhost:5102 http://localhost:8080; do
    for i in {1..30}; do
        if curl -sf "$url/health" >/dev/null 2>&1; then
            echo "  [up] $url"
            break
        fi
        sleep 1
        if [[ $i == 30 ]]; then
            echo "  [TIMEOUT] $url is not responding"
            echo "  tail -50 $LOGS/*.log to diagnose"
            exit 3
        fi
    done
done

echo "[start_services] all services up. Toggles seen by services:"
echo "  gateway:  $(curl -s http://localhost:8080/health | jq -c .)"
echo "  animals:  $(curl -s http://localhost:5101/health | jq -c .toggles)"
echo "  medical:  $(curl -s http://localhost:5102/health | jq -c .toggles)"
echo "  adopters: $(curl -s http://localhost:5103/health | jq -c .)"
