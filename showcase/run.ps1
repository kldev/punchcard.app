<#
.SYNOPSIS
    Punchcard to look at (showcase/docker-compose.yml), project punchcard-showcase, the same as showcase/run.sh.
.DESCRIPTION
    up (default)  build and start: database, migrations, seed, the API with the page; waits for it
    stop          stop the containers, keep the data (start brings them back)
    start         start the stopped showcase without building
    status        the containers
    logs [svc]    follow the logs
    down          remove the containers and the data
.EXAMPLE
    showcase/run.ps1
#>
param(
    [Parameter(Position = 0)]
    [ValidateSet('up', 'start', 'stop', 'status', 'logs', 'down')]
    [string] $Command = 'up',

    [Parameter(Position = 1, ValueFromRemainingArguments)]
    [string[]] $Rest = @()
)

$ErrorActionPreference = 'Stop'
$port = if ($env:SHOWCASE_PORT) { $env:SHOWCASE_PORT } else { '8090' }
$admin = if ($env:ADMIN_PASSWORD) { $env:ADMIN_PASSWORD } else { 'admin512!' }
$demo = if ($env:DEMO_PASSWORD) { $env:DEMO_PASSWORD } else { 'demo512!' }

function Invoke-Compose {
    docker compose -f "$PSScriptRoot/docker-compose.yml" @args
    if ($LASTEXITCODE -ne 0) { throw "docker compose $args failed ($LASTEXITCODE)" }
}

function Test-App {
    try { (Invoke-WebRequest -Uri "http://localhost:$port/health" -UseBasicParsing -TimeoutSec 5).StatusCode -eq 200 } catch { $false }
}

function Wait-App {
    for ($i = 0; $i -lt 90 -and -not (Test-App); $i++) { Start-Sleep -Seconds 5 }
    if (-not (Test-App)) {
        Invoke-Compose logs --tail 50 seed app
        throw "The showcase did not start: http://localhost:$port/health"
    }
    Write-Host "Punchcard showcase: http://localhost:$port"
    Write-Host "  administrator / $admin   (owner)"
    Write-Host "  demo people / ${demo}: arkadiusz.palka (owner), natanael.zukowska (manager),"
    Write-Host "  wawrzyniec.kaczmarski (supervisor), elzbieta.maslowska (employee); more in People and accounts"
}

switch ($Command) {
    'up' { Invoke-Compose up -d --build; Wait-App }
    'start' { Invoke-Compose up -d; Wait-App }
    'stop' { Invoke-Compose stop }
    'status' { Invoke-Compose ps -a }
    'logs' { Invoke-Compose logs -f @Rest }
    'down' { Invoke-Compose down -v --remove-orphans }
}
