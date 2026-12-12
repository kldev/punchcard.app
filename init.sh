
#!/usr/bin/env bash
set -euo pipefail

cd "$(dirname "$0")"

ENV_FILE="sql.env"
PROJECT="src/Punchcard.Api"

if [[ -s "$ENV_FILE" ]]; then
    # Added after the first version of sql.env: passwords of the seeded administrator and test employees.
    if ! grep -q '^ADMIN_PASSWORD=' "$ENV_FILE"; then
        ADMIN_PASSWORD=$(openssl rand -hex 16)
        echo "ADMIN_PASSWORD=${ADMIN_PASSWORD}" >> "$ENV_FILE"
        dotnet user-secrets --project "$PROJECT" set "Seed:Passwords:administrator" "${ADMIN_PASSWORD}"
        echo "ADMIN_PASSWORD added to $ENV_FILE and .NET User Secrets."
    fi
    if ! grep -q '^TEST_PASSWORD=' "$ENV_FILE"; then
        TEST_PASSWORD=$(openssl rand -hex 8)
        echo "TEST_PASSWORD=${TEST_PASSWORD}" >> "$ENV_FILE"
        dotnet user-secrets --project "$PROJECT" set "Seed:TestPassword" "${TEST_PASSWORD}"
        echo "TEST_PASSWORD added to $ENV_FILE and .NET User Secrets."
    fi
    echo "$ENV_FILE already exists. Skipping password generation."
    exit 0
fi

if ! command -v openssl >/dev/null 2>&1; then
    echo "ERROR: openssl is required."
    exit 1
fi

PASSWORD=$(openssl rand -hex 32)
ADMIN_PASSWORD=$(openssl rand -hex 16)
TEST_PASSWORD=$(openssl rand -hex 8)

cat > "$ENV_FILE" <<EOF
ACCEPT_EULA=Y
MSSQL_SA_PASSWORD=${PASSWORD}
MSSQL_MEMORY_LIMIT_MB=4096
TZ=Europe/Warsaw
ADMIN_PASSWORD=${ADMIN_PASSWORD}
TEST_PASSWORD=${TEST_PASSWORD}
EOF

chmod 600 "$ENV_FILE"

echo "$ENV_FILE created successfully."
echo "MSSQL SA password generated."

dotnet user-secrets --project "$PROJECT" init

dotnet user-secrets --project "$PROJECT" set \
    "Database:ConnectionString" \
    "Server=tcp:127.0.0.1,2443;Database=punchcard;User ID=sa;Password=${PASSWORD};TrustServerCertificate=True;Encrypt=True"

dotnet user-secrets --project "$PROJECT" set "Seed:Passwords:administrator" "${ADMIN_PASSWORD}"
dotnet user-secrets --project "$PROJECT" set "Seed:TestPassword" "${TEST_PASSWORD}"

echo "Database connection string, administrator and test passwords saved to .NET User Secrets."
