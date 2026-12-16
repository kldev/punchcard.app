#!/usr/bin/env bash
# A clean Punchcard for the end-to-end tests: a separate docker compose project (punchcard-e2e) with its own database,
# migrated and seeded with the scenario software-house, and the API (with the page) built from the working tree.
# The development stack (punchcard, SQL Server on :2443) is not touched. Needs .env (./init.sh).
#   e2e/stack.sh        start over: remove the old e2e stack and its data, build, migrate, seed, start the API
#   e2e/stack.sh down   remove the e2e stack and its data
set -euo pipefail
cd "$(dirname "$0")/../.."

export COMPOSE_PROJECT_NAME=punchcard-e2e
export APP_PORT=${E2E_APP_PORT:-8095} DB_PORT=${E2E_DB_PORT:-2444}
compose=(docker compose -f docker-compose.yml -f web/e2e/compose.e2e.yml)

"${compose[@]}" down -v --remove-orphans
[ "${1:-}" = down ] && exit 0

# api waits for seed, seed for migrate, migrate for db-init, db-init for a healthy mssql (depends_on)
"${compose[@]}" up -d --build api
for _ in $(seq 1 60); do
  curl -sf -o /dev/null "http://localhost:$APP_PORT/health" && break
  sleep 5
done
curl -sf -o /dev/null "http://localhost:$APP_PORT/health" || { "${compose[@]}" logs --tail 50 seed api; exit 1; }
echo "E2E stack ready: http://localhost:$APP_PORT. Run: yarn e2e"
