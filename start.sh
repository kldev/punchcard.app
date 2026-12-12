#!/usr/bin/env bash
set -euo pipefail

cd "$(dirname "$0")"

# Aspire: SQL Server, migrations, seed and the API in one dashboard. Needs no sql.env (Aspire generates the passwords).
case "${1:-}" in
    aspire)
        exec aspire run --project src/Punchcard.AppHost/Punchcard.AppHost.csproj
        ;;
    aspire-reset)
        read -r -p "Delete Aspire's SQL Server container and its database volume? [y/N] " answer
        [[ "$answer" == [yY] ]] || {
            echo "Nothing deleted."
            exit 0
        }
        # Only the container on this project's volume: other Aspire projects name theirs sql-... too.
        docker ps -aq --filter "volume=punchcard-sql-data" | xargs -r docker rm -f
        docker volume rm -f punchcard-sql-data
        exit 0
        ;;
esac

ENV_FILE="./sql.env"

if [[ ! -s "$ENV_FILE" ]]; then
    echo "ERROR: sql.env does not exist or is empty."
    echo "Run ./init.sh first to generate the configuration."
    exit 1
fi

set -a
. "$ENV_FILE"
set +a

base=(docker compose -f docker-compose.yml)

summary() {
    echo
    echo "SQL Server is up"
    echo "dbx (database client): http://localhost:4224, server mssql:1433, user sa"
}

case "${1:-up}" in
    up)
        "${base[@]}" up -d --build --remove-orphans
        summary
        ;;
    migrate)
        "${base[@]}" up --build --no-deps migrate
        ;;
    seed)
        "${base[@]}" up --build --no-deps seed
        ;;
    logs)
        shift
        "${base[@]}" logs -f --tail 100 "$@"
        ;;
    down)
        "${base[@]}" down --remove-orphans
        ;;
    reset)
        read -r -p "Delete the local database, files and node_modules volume? [y/N] " answer
        [[ "$answer" == [yY] ]] || {
            echo "Nothing deleted."
            exit 0
        }
        "${base[@]}" down --remove-orphans --volumes
        ;;
    *)
        sed -n '2,9p' "$0"
        exit 1
        ;;
esac
