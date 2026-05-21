#!/usr/bin/env bash
# scripts/stop_services.sh
# Stop all services started by start_services.sh.

set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
LOGS="$ROOT/logs"

for name in gateway medical animals adopters; do
    pidfile="$LOGS/${name}.pid"
    if [[ -f "$pidfile" ]]; then
        pid=$(cat "$pidfile")
        if kill -0 "$pid" 2>/dev/null; then
            echo "[stop_services] stopping $name (pid $pid)"
            kill -TERM "$pid" 2>/dev/null || true
        fi
        rm -f "$pidfile"
    fi
done

# Belt-and-braces: kill any remaining dotnet processes from this tree.
pkill -f "PetRescue\." 2>/dev/null || true

sleep 2
echo "[stop_services] done."
