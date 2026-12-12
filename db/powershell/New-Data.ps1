<#
.SYNOPSIS
    A new data changeset for today: db/changelog/<yyyy>/2-data/. -Dev for local development data only (context:dev).
    Asks for the name when it is omitted, and then whether it is dev only.
.EXAMPLE
    ./db/powershell/New-Data.ps1 "demo projects" -Dev
#>
param(
    [Parameter(Position = 0, ValueFromRemainingArguments)] [string[]] $Name,
    [switch] $Dev
)

& (Join-Path $PSScriptRoot 'New-Changeset.ps1') data @Name -Dev:$Dev
