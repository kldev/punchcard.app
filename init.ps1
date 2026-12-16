<#
.SYNOPSIS
    The local configuration, the same as init.sh: sql.env (SQL Server sa password, administrator password) and the
    API's .NET User Secrets (connection string, administrator password).
.DESCRIPTION
    When sql.env already exists nothing is generated again; only ADMIN_PASSWORD is added if it is missing.
.EXAMPLE
    ./init.ps1
#>

$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$envFile = Join-Path $PSScriptRoot 'sql.env'
$project = 'src/Punchcard.Api'

# A random secret as lower-case hex, like openssl rand -hex <bytes>. Written for Windows PowerShell 5.1 too.
function New-HexSecret([int] $Bytes) {
    $buffer = New-Object byte[] $Bytes
    $generator = [Security.Cryptography.RandomNumberGenerator]::Create()
    try { $generator.GetBytes($buffer) } finally { $generator.Dispose() }
    -join ($buffer | ForEach-Object { $_.ToString('x2') })
}

function Invoke-Native([string] $Exe, [string[]] $Arguments) {
    & $Exe @Arguments
    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }
}

# sql.env is read by docker compose: UTF-8 without BOM and LF line ends.
function Write-EnvFile([string] $Text, [switch] $Append) {
    $encoding = [Text.UTF8Encoding]::new($false)
    if ($Append) {
        [IO.File]::AppendAllText($envFile, $Text, $encoding)
    } else {
        [IO.File]::WriteAllText($envFile, $Text, $encoding)
    }
}

if ((Test-Path $envFile) -and (Get-Item $envFile).Length -gt 0) {
    # Added after the first version of sql.env: the password of the seeded administrator.
    if (-not (Select-String -Path $envFile -Pattern '^ADMIN_PASSWORD=' -Quiet)) {
        $adminPassword = New-HexSecret 16
        $content = Get-Content -Raw $envFile
        $separator = if ($content.EndsWith("`n")) { '' } else { "`n" }
        Write-EnvFile "${separator}ADMIN_PASSWORD=$adminPassword`n" -Append
        Invoke-Native 'dotnet' @('user-secrets', '--project', $project, 'set', 'Seed:Passwords:administrator', $adminPassword)
        Write-Host 'ADMIN_PASSWORD added to sql.env and .NET User Secrets.'
    }
    # Made before the "Sa-" prefix: SQL Server refuses it on a new database volume.
    if (Select-String -Path $envFile -Pattern '^MSSQL_SA_PASSWORD=[0-9a-f]*$' -CaseSensitive -Quiet) {
        Write-Warning 'The sa password in sql.env is hex only, which SQL Server refuses on a new database. Delete sql.env, run ./init.ps1 again, then ./start.ps1 reset.'
    }
    Write-Host 'sql.env already exists. Skipping password generation.'
    exit 0
}

# SQL Server wants three of four character sets (upper, lower, digits, symbols); hex has two, so a fixed "Sa-"
# adds the other two. Nothing that needs quoting in a connection string or a command line (no ; = $).
$password = "Sa-$(New-HexSecret 32)"
$adminPassword = New-HexSecret 16

$lines = @(
    'ACCEPT_EULA=Y'
    "MSSQL_SA_PASSWORD=$password"
    'MSSQL_MEMORY_LIMIT_MB=4096'
    'TZ=Europe/Warsaw'
    "ADMIN_PASSWORD=$adminPassword"
)
Write-EnvFile (($lines -join "`n") + "`n")

# Only the owner reads the file, as chmod 600 in init.sh.
# $IsWindows does not exist in Windows PowerShell 5.1 (the Desktop edition), which runs only on Windows.
if ($IsWindows -or $PSVersionTable.PSEdition -eq 'Desktop') {
    $null = icacls $envFile /inheritance:r /grant:r "${env:USERNAME}:(R,W)"
} else {
    chmod 600 $envFile
}

Write-Host 'sql.env created successfully.'
Write-Host 'MSSQL SA password generated.'

Invoke-Native 'dotnet' @('user-secrets', '--project', $project, 'init')

Invoke-Native 'dotnet' @(
    'user-secrets', '--project', $project, 'set',
    'Database:ConnectionString',
    "Server=tcp:127.0.0.1,2443;Database=punchcard;User ID=sa;Password=$password;TrustServerCertificate=True;Encrypt=True"
)

Invoke-Native 'dotnet' @('user-secrets', '--project', $project, 'set', 'Seed:Passwords:administrator', $adminPassword)

Write-Host 'Database connection string and administrator password saved to .NET User Secrets.'
