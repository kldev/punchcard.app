
#!/usr/bin/env bash
set -euo pipefail

ENV_FILE="sql.env"

if [[ -s "$ENV_FILE" ]]; then
    echo "$ENV_FILE already exists. Skipping."
    exit 0
fi

PASSWORD=$(openssl rand -base64 32 | tr -d '/+=' | cut -c1-32)

cat > "$ENV_FILE" <<EOF
ACCEPT_EULA=Y
MSSQL_SA_PASSWORD=${PASSWORD}
MSSQL_MEMORY_LIMIT_MB=4096
TZ=Europe/Warsaw
EOF

chmod 600 "$ENV_FILE"

echo "$ENV_FILE created successfully."
echo "MSSQL SA password generated."
