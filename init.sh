
#!/usr/bin/env bash
set -euo pipefail

cd "$(dirname "$0")"

ENV_FILE=".env"
PROJECT="src/Punchcard.Api"

# The file was sql.env before; docker compose reads .env by itself, so plain docker compose commands work too.
if [[ -s sql.env && ! -e "$ENV_FILE" ]]; then
    mv sql.env "$ENV_FILE" && [[ -s "$ENV_FILE" ]] || {
        echo "ERROR: could not rename sql.env to $ENV_FILE; rename it by hand and run ./init.sh again."
        exit 1
    }
    echo "sql.env renamed to $ENV_FILE."
fi

if [[ -s "$ENV_FILE" ]]; then
    # Added after the first version of .env: the password of the seeded administrator.
    if ! grep -q '^ADMIN_PASSWORD=' "$ENV_FILE"; then
        ADMIN_PASSWORD=$(openssl rand -hex 16)
        echo "ADMIN_PASSWORD=${ADMIN_PASSWORD}" >> "$ENV_FILE"
        dotnet user-secrets --project "$PROJECT" set "Seed:Passwords:administrator" "${ADMIN_PASSWORD}"
        echo "ADMIN_PASSWORD added to $ENV_FILE and .NET User Secrets."
    fi
    # Made before the "Sa-" prefix: SQL Server refuses it on a new database volume.
    if grep -q '^MSSQL_SA_PASSWORD=[0-9a-f]*$' "$ENV_FILE"; then
        echo "WARNING: the sa password in $ENV_FILE is hex only, which SQL Server refuses on a new database."
        echo "Delete $ENV_FILE, run ./init.sh again, then ./start.sh reset."
    fi
    echo "$ENV_FILE already exists. Skipping password generation."
    exit 0
fi

if ! command -v openssl >/dev/null 2>&1; then
    echo "ERROR: openssl is required."
    exit 1
fi

# SQL Server wants three of four character sets (upper, lower, digits, symbols); hex has two, so a fixed "Sa-"
# adds the other two. Nothing that needs quoting in a connection string or a command line (no ; = $).
PASSWORD="Sa-$(openssl rand -hex 32)"
ADMIN_PASSWORD=$(openssl rand -hex 16)

cat > "$ENV_FILE" <<EOF
ACCEPT_EULA=Y
MSSQL_SA_PASSWORD=${PASSWORD}
MSSQL_MEMORY_LIMIT_MB=4096
TZ=Europe/Warsaw
ADMIN_PASSWORD=${ADMIN_PASSWORD}
EOF

chmod 600 "$ENV_FILE"

echo "$ENV_FILE created successfully."
echo "MSSQL SA password generated."

dotnet user-secrets --project "$PROJECT" init

dotnet user-secrets --project "$PROJECT" set \
    "Database:ConnectionString" \
    "Server=tcp:127.0.0.1,2443;Database=punchcard;User ID=sa;Password=${PASSWORD};TrustServerCertificate=True;Encrypt=True"

dotnet user-secrets --project "$PROJECT" set "Seed:Passwords:administrator" "${ADMIN_PASSWORD}"

echo "Database connection string and administrator password saved to .NET User Secrets."
