<#
.SYNOPSIS
    A new view or table function in db/changelog/routines/<views|functions>/<name>.sql with a runOnChange changeset:
    edit the file later and Liquibase runs it again. Every parameter left out is asked for.
.EXAMPLE
    ./db/powershell/New-Routine.ps1
.EXAMPLE
    ./db/powershell/New-Routine.ps1 view sign_in_history "the sign-in attempts of accounts for reading"
.EXAMPLE
    ./db/powershell/New-Routine.ps1 function seed_accounts
#>
[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [ValidateSet('view', 'function')]
    [string] $Kind,

    # snake_case, without the schema.
    [Parameter(Position = 1)]
    [ValidatePattern('^[a-z][a-z0-9_]*$')]
    [string] $Name,

    # What it returns, for the changeset's comment; the name with spaces when omitted.
    [Parameter(Position = 2)]
    [string] $Comment,

    [string] $Schema = 'app'
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Prompts.ps1')

$asked = -not $Name
if (-not $Kind) {
    $Kind = Read-Choice 'Routine' @('view', 'function')
}
if (-not $Name) {
    $Name = Read-Text 'Name (snake_case, without the schema)' { param($t) $t -cmatch '^[a-z][a-z0-9_]*$' } `
        'lower-case letters, digits and _, starting with a letter'
}
if (-not $Comment) {
    $Comment = if ($asked) { Read-Text 'Comment' -Default $Name.Replace('_', ' ') } else { $Name.Replace('_', ' ') }
}

$dbDir = Split-Path -Parent $PSScriptRoot
$dir = Join-Path $dbDir "changelog/routines/$($Kind)s"
$file = Join-Path $dir "$Name.sql"
if (Test-Path $file) {
    throw "$file exists already: edit it, it runs again (runOnChange)."
}
New-Item -ItemType Directory -Force -Path $dir | Out-Null

$author = if ($env:CHANGESET_AUTHOR) { $env:CHANGESET_AUTHOR } else { 'developer' }
$body = if ($Kind -eq 'view') {
    @("CREATE OR ALTER VIEW $Schema.$Name", 'AS', 'SELECT')
}
else {
    @("CREATE OR ALTER FUNCTION $Schema.$Name()", 'RETURNS TABLE', 'AS', 'RETURN', '    SELECT')
}

$lines = @(
    '--liquibase formatted sql'
    ''
    "--changeset ${author}:$Schema.$Name runOnChange:true splitStatements:false"
    "--comment: $Comment"
    ''
) + $body

# LF and UTF-8 without BOM on every system: Liquibase checksums the file's text.
[IO.File]::WriteAllText($file, (($lines -join "`n") + "`n"), [Text.UTF8Encoding]::new($false))

# The path under db/, without [IO.Path]::GetRelativePath, which Windows PowerShell 5.1 (.NET Framework) lacks.
"db/" + $file.Substring($dbDir.Length).TrimStart('\', '/').Replace('\', '/')
