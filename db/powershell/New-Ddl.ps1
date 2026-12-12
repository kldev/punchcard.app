<#
.SYNOPSIS
    A new DDL changeset for today (tables, indexes, triggers, procedures): db/changelog/<yyyy>/1-ddl/. Asks for the name
    when it is omitted.
.EXAMPLE
    ./db/powershell/New-Ddl.ps1 "sign in log table"
#>
param([Parameter(Position = 0, ValueFromRemainingArguments)] [string[]] $Name)

& (Join-Path $PSScriptRoot 'New-Changeset.ps1') ddl @Name
