<#
.SYNOPSIS
    The local stack, the same as start.sh: docker compose (SQL Server, db-init, Liquibase, seed) or Aspire.
.DESCRIPTION
    up (default)  SQL Server at localhost:2443, migrations, seed, dbx at http://localhost:4224
    migrate       Liquibase migrate only
    seed          seed only
    logs [svc]    follow the logs, of all services or of the ones named
    down          stop and remove the containers, keep the database
    reset         remove the containers and the volumes (asks first)
    aspire        SQL Server, migrations, seed and the API in Aspire's dashboard (no sql.env)
    aspire-reset  remove Aspire's SQL Server container and its volume (asks first)

    Compose needs sql.env: run ./init.sh first.
.EXAMPLE
    ./start.ps1
.EXAMPLE
    ./start.ps1 logs migrate
#>
param(
    [Parameter(Position = 0)]
    [ValidateSet('up', 'migrate', 'seed', 'logs', 'down', 'reset', 'aspire', 'aspire-reset')]
    [string] $Command = 'up',

    [Parameter(Position = 1, ValueFromRemainingArguments)]
    [string[]] $Rest = @()
)

$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

function Confirm-Delete([string] $Question) {
    $answer = Read-Host "$Question [y/N]"
    if ($answer -notmatch '^[yY]$') {
        Write-Host 'Nothing deleted.'
        return $false
    }
    return $true
}

# Stops the script when a native command fails, as set -e does in start.sh.
function Invoke-Native([string] $Exe, [string[]] $Arguments) {
    & $Exe @Arguments
    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }
}

# Aspire: SQL Server, migrations, seed and the API in one dashboard. Needs no sql.env (Aspire generates the passwords).
switch ($Command) {
    'aspire' {
        Invoke-Native 'aspire' @('run', '--project', 'src/Punchcard.AppHost/Punchcard.AppHost.csproj')
        exit 0
    }
    'aspire-reset' {
        if (-not (Confirm-Delete "Delete Aspire's SQL Server container and its database volume?")) {
            exit 0
        }
        # Only the container on this project's volume: other Aspire projects name theirs sql-... too.
        $containers = @(docker ps -aq --filter 'volume=punchcard-sql-data')
        if ($containers.Count -gt 0) {
            Invoke-Native 'docker' (@('rm', '-f') + $containers)
        }
        Invoke-Native 'docker' @('volume', 'rm', '-f', 'punchcard-sql-data')
        exit 0
    }
}

$envFile = Join-Path $PSScriptRoot 'sql.env'
if (-not (Test-Path $envFile) -or (Get-Item $envFile).Length -eq 0) {
    Write-Host 'ERROR: sql.env does not exist or is empty.'
    Write-Host 'Run ./init.sh first to generate the configuration.'
    exit 1
}

# --env-file gives compose the variables of sql.env (MSSQL_SA_PASSWORD, ADMIN_PASSWORD) without putting them in the
# environment of this shell.
$base = @('compose', '--env-file', 'sql.env', '-f', 'docker-compose.yml')

switch ($Command) {
    'up' {
        Invoke-Native 'docker' ($base + @('up', '-d', '--build', '--remove-orphans'))
        Write-Host ''
        Write-Host 'SQL Server is up'
        Write-Host 'dbx (database client): http://localhost:4224, server mssql:1433, user sa'
    }
    'migrate' {
        Invoke-Native 'docker' ($base + @('up', '--build', '--no-deps', 'migrate'))
    }
    'seed' {
        Invoke-Native 'docker' ($base + @('up', '--build', '--no-deps', 'seed'))
    }
    'logs' {
        Invoke-Native 'docker' ($base + @('logs', '-f', '--tail', '100') + $Rest)
    }
    'down' {
        Invoke-Native 'docker' ($base + @('down', '--remove-orphans'))
    }
    'reset' {
        if (Confirm-Delete 'Delete the local database, files and node_modules volume?') {
            Invoke-Native 'docker' ($base + @('down', '--remove-orphans', '--volumes'))
        }
    }
}
