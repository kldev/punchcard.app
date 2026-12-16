<#
.SYNOPSIS
    The stack of the end-to-end tests from the root of the repository: the same as web/e2e/stack.ps1.
.DESCRIPTION
    up (default) | stop | start | status | logs [svc] | down - see web/e2e/stack.ps1. The tests: cd web; yarn e2e
.EXAMPLE
    ./e2e.ps1 stop
#>
param(
    [Parameter(Position = 0)]
    [ValidateSet('up', 'stop', 'start', 'status', 'logs', 'down')]
    [string] $Command = 'up',

    [Parameter(Position = 1, ValueFromRemainingArguments)]
    [string[]] $Rest = @()
)

& "$PSScriptRoot/web/e2e/stack.ps1" $Command @Rest
