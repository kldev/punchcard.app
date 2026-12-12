#!/usr/bin/env bash
set -euo pipefail

set -a; . ./sql.env; set +a

base=(docker compose -f docker-compose.yml)

"${base[@]}" exec mssql /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -P ${MSSQL_SA_PASSWORD}  -d punchcard