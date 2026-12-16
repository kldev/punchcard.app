#!/usr/bin/env bash
# Punchcard to look at (showcase/docker-compose.yml), project punchcard-showcase. No .env needed.
#   showcase/run.sh            build and start: database, migrations, seed, the API with the page; waits for it
#   showcase/run.sh stop       stop the containers, keep the data (run.sh start brings them back)
#   showcase/run.sh start      start the stopped showcase without building
#   showcase/run.sh status     the containers
#   showcase/run.sh logs [svc] follow the logs
#   showcase/run.sh down       remove the containers and the data
set -euo pipefail
cd "$(dirname "$0")"
compose=(docker compose -f docker-compose.yml)
port=${SHOWCASE_PORT:-8090}

wait_app() {
  for _ in $(seq 1 90); do
    curl -sf -o /dev/null "http://localhost:$port/health" && break
    sleep 5
  done
  curl -sf -o /dev/null "http://localhost:$port/health" || { "${compose[@]}" logs --tail 50 seed app; exit 1; }
  cat <<MSG
Punchcard showcase: http://localhost:$port
  administrator / ${ADMIN_PASSWORD:-admin512!}   (owner)
  demo people / ${DEMO_PASSWORD:-demo512!}: arkadiusz.palka (owner), natanael.zukowska (manager),
  wawrzyniec.kaczmarski (supervisor), elzbieta.maslowska (employee); more in People and accounts
MSG
}

case "${1:-up}" in
  up) "${compose[@]}" up -d --build && wait_app ;;
  start) "${compose[@]}" up -d && wait_app ;;
  stop) exec "${compose[@]}" stop ;;
  status) exec "${compose[@]}" ps -a ;;
  logs) shift; exec "${compose[@]}" logs -f "$@" ;;
  down) exec "${compose[@]}" down -v --remove-orphans ;;
  *) echo "Usage: $0 [up|start|stop|status|logs [svc]|down]" >&2; exit 2 ;;
esac
