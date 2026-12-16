#!/usr/bin/env bash
# A clean Punchcard for the end-to-end tests: a separate docker compose project (punchcard-e2e) with its own database,
# migrated and seeded with the scenario software-house, and the API (with the page) built from the working tree.
# The development stack (punchcard, SQL Server on :2443) is not touched. Needs .env (./init.sh).
#   e2e/stack.sh            start over (up): remove the old e2e stack and its data, build, migrate, seed, start the API
#   e2e/stack.sh stop       stop the containers, keep them and the data
#   e2e/stack.sh start      start the stopped stack as it was, without building
#   e2e/stack.sh status     the containers of the e2e stack
#   e2e/stack.sh logs [svc] follow the logs
#   e2e/stack.sh down       remove the e2e stack and its data
# The same in PowerShell: e2e/stack.ps1; from the root of the repository: ./e2e.sh, ./e2e.ps1.
set -euo pipefail
cd "$(dirname "$0")/../.."

export COMPOSE_PROJECT_NAME=punchcard-e2e
export APP_PORT=${E2E_APP_PORT:-8095} DB_PORT=${E2E_DB_PORT:-2444}
compose=(docker compose -f docker-compose.yml -f web/e2e/compose.e2e.yml)

case "${1:-up}" in
  up) ;;
  stop) exec "${compose[@]}" stop ;;
  start) "${compose[@]}" up -d api ;;
  status) exec "${compose[@]}" ps -a ;;
  logs) shift; exec "${compose[@]}" logs -f "$@" ;;
  down) exec "${compose[@]}" down -v --remove-orphans ;;
  *) echo "Usage: $0 [up|stop|start|status|logs [svc]|down]" >&2; exit 2 ;;
esac

if [ "${1:-up}" = up ]; then
  "${compose[@]}" down -v --remove-orphans
  # api waits for seed, seed for migrate, migrate for db-init, db-init for a healthy mssql (depends_on)
  "${compose[@]}" up -d --build api
fi
for _ in $(seq 1 60); do
  curl -sf -o /dev/null "http://localhost:$APP_PORT/health" && break
  sleep 5
done
curl -sf -o /dev/null "http://localhost:$APP_PORT/health" || { "${compose[@]}" logs --tail 50 seed api; exit 1; }
echo "E2E stack ready: http://localhost:$APP_PORT. Run: yarn e2e"
