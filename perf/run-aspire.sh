#!/usr/bin/env bash
# Load test against the stack of the Aspire AppHost. When the API does not answer, starts `aspire run` in the background
# (SQL Server, migrations, seed, API on https://localhost:7219) and waits until /health answers; when it answers,
# Aspire is running already and nothing is started. Then runs k6. Aspire stays running after the test either way:
# stop it from its terminal or dashboard.
#
#   perf/run-aspire.sh                         # perf/k6/accounts.js, 100 readers and 5 admins
#   perf/run-aspire.sh perf/k6/accounts.js -e VUS=50 -e HOLD=30s
#
# Needs: Docker, the Aspire CLI, k6. The administrator password is Aspire's generated parameter admin-password, read
# from its secrets and passed to k6 as an environment variable, never on the command line.
# Under Aspire the API runs in Debug, Development and exports telemetry: slower than perf/run.sh (Release).
set -euo pipefail
cd "$(dirname "$0")/.."

script="${1:-perf/k6/accounts.js}"
[[ $# -gt 0 ]] && shift

url="https://localhost:7219"
results="perf/results"
apphost="src/Punchcard.AppHost/Punchcard.AppHost.csproj"
mkdir -p "$results"

healthy() { [[ "$(curl -sk -o /dev/null -w '%{http_code}' --max-time 3 "$url/health" || true)" == 200 ]]; }

if healthy; then
    echo "The API answers already: Aspire is running, nothing to start."
else
    echo "Starting Aspire (log: $results/aspire.log)..."
    # setsid + nohup: Aspire gets a session of its own and keeps running after this script ends.
    setsid nohup aspire run --project "$apphost" >"$results/aspire.log" 2>&1 < /dev/null &
    aspire_pid=$!
    echo "Aspire runs as process $aspire_pid; it stays running after the test."

    echo "Waiting for $url/health (migrations and the seed of the demo scenario come first)..."
    for _ in $(seq 1 120); do
        if ! kill -0 "$aspire_pid" 2>/dev/null; then
            echo "Aspire stopped before the API answered; its log:"
            tail -n 30 "$results/aspire.log"
            exit 1
        fi
        healthy && break
        sleep 3
    done
    healthy || {
        echo "The API did not answer /health in 6 minutes; the log of Aspire:"
        tail -n 30 "$results/aspire.log"
        exit 1
    }
fi

# The AppHost's UserSecretsId names the folder where Aspire keeps its generated parameters.
secrets_id=$(sed -n 's:.*<UserSecretsId>\(.*\)</UserSecretsId>.*:\1:p' "$apphost")
ADMIN_PASSWORD=$(python3 -c '
import json, glob, sys
for path in glob.glob(sys.argv[1]):
    value = json.load(open(path)).get("Parameters:admin-password")
    if value:
        print(value)
        break
' "$HOME/.aspire/secrets/$secrets_id/*.json")
[[ -n "$ADMIN_PASSWORD" ]] || { echo "No admin-password in ~/.aspire/secrets/$secrets_id/."; exit 1; }
export ADMIN_PASSWORD

echo "Running k6: $script"
status=0
k6 run -e BASE_URL="$url" --summary-export "$results/summary-aspire.json" "$script" "$@" || status=$?
echo "k6 exit code: $status (summary: $results/summary-aspire.json)"
exit "$status"
