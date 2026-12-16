<#
.SYNOPSIS
    The clean Punchcard of the end-to-end tests, the same as e2e/stack.sh: a separate docker compose project
    (punchcard-e2e) with its own database, seeded with the scenario software-house, and the API built from the working tree.
.DESCRIPTION
    up (default)  start over: remove the old e2e stack and its data, build, migrate, seed, start the API
    stop          stop the containers, keep them and the data (start brings them back)
    start         start the stopped stack as it was, without building (migrate and seed find nothing to do)
    status        the containers of the e2e stack
    logs [svc]    follow the logs, of all services or of the ones named
    down          remove the e2e stack and its data

    The development stack (punchcard, SQL Server on :2443) is not touched. Needs .env (./init.ps1).
    Ports: E2E_APP_PORT (8095) and E2E_DB_PORT (2444).
.EXAMPLE
    web/e2e/stack.ps1
.EXAMPLE
    web/e2e/stack.ps1 stop
#>
param(
    [Parameter(Position = 0)]
    [ValidateSet('up', 'stop', 'start', 'status', 'logs', 'down')]
    [string] $Command = 'up',

    [Parameter(Position = 1, ValueFromRemainingArguments)]
    [string[]] $Rest = @()
)

$ErrorActionPreference = 'Stop'
Set-Location (Resolve-Path "$PSScriptRoot/../..")

$env:COMPOSE_PROJECT_NAME = 'punchcard-e2e'
$env:APP_PORT = if ($env:E2E_APP_PORT) { $env:E2E_APP_PORT } else { '8095' }
$env:DB_PORT = if ($env:E2E_DB_PORT) { $env:E2E_DB_PORT } else { '2444' }
$health = "http://localhost:$($env:APP_PORT)/health"

function Invoke-Compose {
    docker compose -f docker-compose.yml -f web/e2e/compose.e2e.yml @args
    if ($LASTEXITCODE -ne 0) { throw "docker compose $args failed ($LASTEXITCODE)" }
}

function Test-Health {
    try { (Invoke-WebRequest -Uri $health -UseBasicParsing -TimeoutSec 5).StatusCode -eq 200 } catch { $false }
}

# The API answers /health: every 5 seconds, at most 5 minutes; else the last logs of seed and api.
function Wait-Api {
    for ($i = 0; $i -lt 60 -and -not (Test-Health); $i++) { Start-Sleep -Seconds 5 }
    if (-not (Test-Health)) {
        Invoke-Compose logs --tail 50 seed api
        throw "The e2e API did not start: $health"
    }
    Write-Host "E2E stack ready: http://localhost:$($env:APP_PORT). Run: yarn e2e"
}

switch ($Command) {
    'up' {
        Invoke-Compose down -v --remove-orphans
        # api waits for seed, seed for migrate, migrate for db-init, db-init for a healthy mssql (depends_on)
        Invoke-Compose up -d --build api
        Wait-Api
    }
    'stop' { Invoke-Compose stop }
    'start' {
        Invoke-Compose up -d api
        Wait-Api
    }
    'status' { Invoke-Compose ps -a }
    'logs' { Invoke-Compose logs -f @Rest }
    'down' { Invoke-Compose down -v --remove-orphans }
}
