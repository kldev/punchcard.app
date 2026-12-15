<#
.SYNOPSIS
    A new file in a module of the changelog, db/changelog/<nn>-<module>/ (db/changelog.yaml explains the layout).
    The same as db/scripts/new-sql.sh, byte for byte. Every parameter left out is asked for.
.DESCRIPTION
    Module: an existing one (projects or 04-projects) or a new one, which gets the next number.
    Kind:
      table      <nn>-<schema>.<name>.table.sql, runs once (until production: edit it in place, then ./start.ps1 reset)
      function   <schema>.<name>.function.sql    \
      view       <schema>.<name>.view.sql         | runOnChange: edit the file later, it runs again
      procedure  <schema>.<name>.procedure.sql   /
      audit      <schema>.tr_<table>_audit.trigger.sql: the audit trigger of a table (name = the table)
      data       <nn>-<name>.data.sql, runs once; -Dev: local development only (context:dev)
    Name: snake_case, with the schema or without it (app); for data, words.
.EXAMPLE
    ./db/powershell/New-Sql.ps1
.EXAMPLE
    ./db/powershell/New-Sql.ps1 projects procedure project_archive
.EXAMPLE
    ./db/powershell/New-Sql.ps1 hours data "demo hours" -Dev
#>
[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [ValidatePattern('^([0-9][0-9]-)?[a-z][a-z0-9-]*$')]
    [string] $Module,

    [Parameter(Position = 1)]
    [ValidateSet('table', 'function', 'view', 'procedure', 'audit', 'data')]
    [string] $Kind,

    [Parameter(Position = 2)]
    [string] $Name,

    [Parameter(Position = 3)]
    [string] $Comment,

    # Data for local development only (context:dev).
    [switch] $Dev
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Prompts.ps1')

$kinds = @('table', 'function', 'view', 'procedure', 'audit', 'data')
$namePattern = '^([a-z][a-z0-9_]*\.)?[a-z][a-z0-9_]*$'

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

$dbDir = Split-Path -Parent $PSScriptRoot
$changelog = Join-Path $dbDir 'changelog'

# The modules there are, in order: 00-core, 01-employees, ...
$modules = @(Get-ChildItem -Path $changelog -Directory | Where-Object Name -Match '^\d{2}-' |
        Sort-Object Name -CaseSensitive | ForEach-Object Name)

if ($Dev -and $Kind -and $Kind -ne 'data') {
    throw '-Dev applies only to data.'
}

$asked = -not $Name
if (-not $Module) {
    $Module = Read-Choice 'Module' (@($modules) + 'a new module')
    if ($Module -eq 'a new module') {
        $Module = Read-Text 'New module (lower-case words joined with -)' { param($t) $t -cmatch '^([0-9][0-9]-)?[a-z][a-z0-9-]*$' } `
            'lower-case letters, digits and -, starting with a letter'
    }
}
if (-not $Kind) {
    $Kind = Read-Choice 'Kind' $kinds
}
if ($Dev -and $Kind -ne 'data') {
    throw '-Dev applies only to data.'
}

# The folder of the module: an existing one by its name with or without the number, or a new one numbered after the last.
$folder = $modules | Where-Object { $_ -ceq $Module -or $_.Substring(3) -ceq $Module } | Select-Object -Last 1
if (-not $folder) {
    if ($Module -match '^\d{2}-') {
        $folder = $Module
    }
    else {
        $last = ($modules | ForEach-Object { [int]$_.Substring(0, 2) } | Measure-Object -Maximum).Maximum
        $next = if ($null -eq $last) { 0 } else { [int]$last + 1 }
        $folder = '{0:D2}-{1}' -f $next, $Module
    }
}
$dir = Join-Path $changelog $folder

if ($Kind -eq 'data') {
    if (-not $Name) {
        $Name = Read-Text 'What the data is' { param($t) [bool](ConvertTo-Slug $t) } 'the name needs letters or digits'
    }
    if (-not (ConvertTo-Slug $Name)) {
        throw 'The name must contain letters or digits.'
    }
    # Asked for only when the name was: a call with a name and no -Dev means no.
    if ($asked -and -not $Dev) {
        $Dev = Read-YesNo 'Only for local development (context:dev)?'
    }
    if (-not $Comment) { $Comment = $Name }
}
else {
    if ($Name -and $Name -cnotmatch $namePattern) {
        throw "The name is snake_case, with the schema or without it: $Name"
    }
    $label = if ($Kind -eq 'audit') { 'Table (snake_case; schema. when not app)' } else { 'Name (snake_case; schema. when not app)' }
    if (-not $Name) {
        $Name = Read-Text $label { param($t) $t -cmatch $namePattern } 'lower-case letters, digits and _, starting with a letter'
    }
    if ($Name.Contains('.')) {
        $schema, $Name = $Name.Split('.', 2)
    }
    else {
        $schema = 'app'
    }
    $table = $Name
    if ($Kind -eq 'audit') { $Name = "tr_${table}_audit" }
    $default = switch ($Kind) {
        'table' { $Name.Replace('_', ' ') }
        'audit' { "the audit trigger of $schema.$table" }
        default { "$Name ($Kind)" }
    }
    if (-not $Comment) {
        $Comment = if ($asked) { Read-Text 'Comment' -Default $default } else { $default }
    }
}

# Next free number in the module for files of one kind: tables, data.
function Get-NextNumber([string] $Suffix) {
    $last = 0
    if (Test-Path $dir) {
        Get-ChildItem -Path $dir -File | Where-Object { $_.Name -match '^\d{2}-' -and $_.Name.EndsWith($Suffix) } |
            ForEach-Object { $last = [Math]::Max($last, [int]$_.Name.Substring(0, 2)) }
    }
    '{0:D2}' -f ($last + 1)
}

$author = if ($env:CHANGESET_AUTHOR) { $env:CHANGESET_AUTHOR } else { 'developer' }
switch ($Kind) {
    'table' {
        $existing = if (Test-Path $dir) {
            Get-ChildItem -Path $dir -File | Where-Object { $_.Name -match ('^\d{2}-' + [regex]::Escape("$schema.$Name.table.sql") + '$') }
        }
        if ($existing) {
            throw "$(@($existing)[0].FullName) exists already: edit it in place, then ./start.ps1 reset (no production yet)."
        }
        $id = "$(Get-NextNumber '.table.sql')-$schema.$Name"
        $file = Join-Path $dir "$id.table.sql"
        $header = "--changeset ${author}:$id splitStatements:false"
    }
    'data' {
        $id = "$(Get-NextNumber '.data.sql')-$(ConvertTo-Slug $Name)"
        $file = Join-Path $dir "$id.data.sql"
        $context = if ($Dev) { ' context:dev' } else { '' }
        $header = "--changeset ${author}:$id$context splitStatements:false"
    }
    default {
        $suffix = if ($Kind -eq 'audit') { 'trigger' } else { $Kind }
        $file = Join-Path $dir "$schema.$Name.$suffix.sql"
        if (Test-Path $file) {
            throw "$file exists already: edit it, it runs again (runOnChange)."
        }
        $header = "--changeset ${author}:$schema.$Name runOnChange:true splitStatements:false"
    }
}
New-Item -ItemType Directory -Force -Path $dir | Out-Null

$body = switch ($Kind) {
    'table' {
        @(
            "CREATE TABLE $schema.$Name"
            '('
            "    id         bigint IDENTITY NOT NULL CONSTRAINT pk_$Name PRIMARY KEY,"
            '    changed_by bigint          NULL,'
            "    changed_at datetime2(3)    NOT NULL CONSTRAINT df_${Name}_changed_at DEFAULT SYSUTCDATETIME()"
            ');'
        )
    }
    'function' { @("CREATE OR ALTER FUNCTION $schema.$Name()", 'RETURNS TABLE', 'AS', 'RETURN', '    SELECT') }
    'view' { @("CREATE OR ALTER VIEW $schema.$Name", 'AS', 'SELECT') }
    'procedure' {
        @(
            "CREATE OR ALTER PROCEDURE $schema.$Name"
            '    @user_id bigint,'
            '    @problems nvarchar(max) = NULL OUTPUT'
            'AS'
            'BEGIN'
            '    SET NOCOUNT, XACT_ABORT ON;'
            ''
            '    IF @user_id IS NULL'
            "        THROW 50001, N'The user is not set.', 1;"
            ''
            '    SET @problems = NULL;'
            'END;'
        )
    }
    'audit' {
        @(
            "-- The audit trigger of $schema.$table, made by audit.audit_trigger_create: whole rows to audit.change_log."
            "EXEC audit.audit_trigger_create @schema = N'$schema', @table = N'$table';"
        )
    }
    'data' { @('--rollback ') }
}

$lines = @(
    '--liquibase formatted sql'
    ''
    $header
    "--comment: $Comment"
    ''
) + $body

# LF and UTF-8 without BOM on every system: Liquibase checksums the file's text.
[IO.File]::WriteAllText($file, (($lines -join "`n") + "`n"), [Text.UTF8Encoding]::new($false))

# The path under db/, without [IO.Path]::GetRelativePath, which Windows PowerShell 5.1 (.NET Framework) lacks.
"db/" + $file.Substring($dbDir.Length).TrimStart('\', '/').Replace('\', '/')
