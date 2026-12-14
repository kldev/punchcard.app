<#
.SYNOPSIS
    A new Liquibase changeset file for today, numbered after the last one of today in its folder:
    db/changelog/<yyyy>/<1-ddl|2-data>/<yyyymmdd>-<nn>-<name>.sql. The same as db/scripts/new-changeset.sh.
    Every parameter left out is asked for: the kind, the name, and for data asked for that way, whether it is dev only.
.EXAMPLE
    ./db/powershell/New-Changeset.ps1
.EXAMPLE
    ./db/powershell/New-Changeset.ps1 ddl "sign in log table"
.EXAMPLE
    ./db/powershell/New-Changeset.ps1 data "demo projects" -Dev
#>
[CmdletBinding()]
param(
    # Asked for when omitted.
    [Parameter(Position = 0)]
    [ValidateSet('ddl', 'data')]
    [string] $Kind,

    # Asked for when omitted.
    [Parameter(Position = 1, ValueFromRemainingArguments)]
    [string[]] $Name,

    # Data for local development only (context:dev).
    [switch] $Dev
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Prompts.ps1')

# Words of the name only: an option the wrapper did not know (New-Ddl.ps1 -Dev) would end up in the file name.
if ($unknown = @($Name | Where-Object { $_ -like '-*' })) {
    throw "Unknown option: $($unknown -join ', ')."
}

if (-not $Kind) {
    $Kind = Read-Choice 'Changeset' @('ddl', 'data')
}

if ($Dev -and $Kind -ne 'data') {
    throw '-Dev applies only to data changesets.'
}

# Slug: lowercase ASCII, words joined with "-" (Polish letters transliterated), as the bash script makes it.
function ConvertTo-Slug([string] $Text) {
    # Code points, not the letters: Windows PowerShell 5.1 reads a script without a BOM as ANSI, so the file stays ASCII.
    $polish = @{
        [string][char]0x0105 = 'a'; [string][char]0x0107 = 'c'; [string][char]0x0119 = 'e'
        [string][char]0x0142 = 'l'; [string][char]0x0144 = 'n'; [string][char]0x00F3 = 'o'
        [string][char]0x015B = 's'; [string][char]0x017A = 'z'; [string][char]0x017C = 'z'
    }
    $slug = -join ($Text.ToLowerInvariant().ToCharArray() | ForEach-Object {
            $c = [string]$_
            if ($polish.ContainsKey($c)) { $polish[$c] } else { $c }
        })
    ($slug -replace '[^a-z0-9]+', '-').Trim('-')
}

$feature = ($Name -join ' ').Trim()
$asked = -not $feature
if ($asked) {
    $feature = Read-Text 'Feature name' { param($t) [bool](ConvertTo-Slug $t) } 'the name needs letters or digits'
}
$slug = ConvertTo-Slug $feature
if (-not $slug) {
    throw 'The feature name must contain letters or digits.'
}

# Asked for only when the name was: a call with a name and no -Dev means no.
if ($asked -and $Kind -eq 'data' -and -not $Dev) {
    $Dev = Read-YesNo 'Only for local development (context:dev)?'
}

$dbDir = Split-Path -Parent $PSScriptRoot
$day = Get-Date -Format 'yyyyMMdd'
$folder = @{ ddl = '1-ddl'; data = '2-data' }[$Kind]
$dir = Join-Path $dbDir "changelog/$($day.Substring(0, 4))/$folder"
New-Item -ItemType Directory -Force -Path $dir | Out-Null

# Next free number for today in this folder.
$last = Get-ChildItem -Path $dir -Filter "$day-*.sql" -File |
    Where-Object Name -Match "^$day-(\d{2})-" |
    ForEach-Object { [int]($_.Name.Substring(9, 2)) } |
    Measure-Object -Maximum
$nn = '{0:D2}' -f ([int]$last.Maximum + 1)

$id = "$day-$nn-$slug"
$file = Join-Path $dir "$id.sql"
$author = if ($env:CHANGESET_AUTHOR) { $env:CHANGESET_AUTHOR } else { 'developer' }
$context = if ($Dev) { ' context:dev' } else { '' }

$lines = @(
    '--liquibase formatted sql'
    ''
    "--changeset ${author}:$id$context splitStatements:false"
    "--comment: $feature"
    ''
)
if ($Kind -eq 'data') {
    $lines += '--rollback '
}

# LF and UTF-8 without BOM on every system: Liquibase checksums the file's text.
[IO.File]::WriteAllText($file, (($lines -join "`n") + "`n"), [Text.UTF8Encoding]::new($false))

# The path under db/, without [IO.Path]::GetRelativePath, which Windows PowerShell 5.1 (.NET Framework) lacks.
"db/" + $file.Substring($dbDir.Length).TrimStart('\', '/').Replace('\', '/')
