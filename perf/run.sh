#!/usr/bin/env bash
# Load test: starts the API with dotnet run in the background (Release, https://localhost:7219, the docker compose
# database), waits until /health answers, runs k6 on its own, and stops the API whatever happens.
#
#   perf/run.sh                         # perf/k6/accounts.js, 100 virtual users
#   perf/run.sh perf/k6/accounts.js -e VUS=50 -e HOLD=30s
#
# Needs: the docker compose database with the demo scenario (./start.sh), sql.env (ADMIN_PASSWORD reaches k6 as an
# environment variable, never on the command line), k6.
set -euo pipefail
cd "$(dirname "$0")/.."

script="${1:-perf/k6/accounts.js}"
[[ $# -gt 0 ]] && shift

url="https://localhost:7219"
results="perf/results"
mkdir -p "$results"

[[ -s sql.env ]] || { echo "sql.env is missing: run ./init.sh and ./start.sh first."; exit 1; }
set -a
. ./sql.env
set +a

echo "Building the API (Release)..."
dotnet build src/Punchcard.Api -c Release -v quiet -nologo >/dev/null

# Production-like: no launch profile (Development), only warnings in the log, so the console does not slow it down.
export ASPNETCORE_ENVIRONMENT=Production
export ASPNETCORE_URLS="$url"
export Logging__LogLevel__Default=Warning
export Database__ConnectionString="Server=localhost,2443;Database=punchcard;User ID=sa;Password=${MSSQL_SA_PASSWORD};TrustServerCertificate=True;Encrypt=True"

# setsid: the API and the processes dotnet run starts get a process group of their own, stopped together below.
setsid dotnet run --project src/Punchcard.Api -c Release --no-build --no-launch-profile >"$results/api.log" 2>&1 &
api=$!
stop_api() {
    if kill -0 "$api" 2>/dev/null; then
        echo "Stopping the API (process group $api)..."
        kill -TERM -- "-$api" 2>/dev/null || true
        for _ in $(seq 1 20); do kill -0 "$api" 2>/dev/null || return 0; sleep 0.5; done
        kill -KILL -- "-$api" 2>/dev/null || true
    fi
}
trap stop_api EXIT INT TERM

echo "Waiting for $url/health..."
for _ in $(seq 1 60); do
    if ! kill -0 "$api" 2>/dev/null; then
        echo "The API stopped before answering; its log:"
        tail -n 30 "$results/api.log"
        exit 1
    fi
    [[ "$(curl -sk -o /dev/null -w '%{http_code}' "$url/health" || true)" == 200 ]] && break
    sleep 1
done
[[ "$(curl -sk -o /dev/null -w '%{http_code}' "$url/health" || true)" == 200 ]] || {
    echo "The API did not answer /health in 60 s; its log:"
    tail -n 30 "$results/api.log"
    exit 1
}

echo "Running k6: $script"
status=0
k6 run -e BASE_URL="$url" --summary-export "$results/summary.json" "$script" "$@" || status=$?
echo "k6 exit code: $status (summary: $results/summary.json, API log: $results/api.log)"
exit "$status"
