# Questions the changeset scripts ask when a parameter is left out. Dot-sourced: . (Join-Path $PSScriptRoot 'Prompts.ps1')

# One of the options, by number; asks again until the answer is one of them.
function Read-Choice([string] $Prompt, [string[]] $Options) {
    for ($i = 0; $i -lt $Options.Count; $i++) {
        Write-Host ("  {0}) {1}" -f ($i + 1), $Options[$i])
    }
    while ($true) {
        $answer = (Read-Host "$Prompt [1-$($Options.Count)]").Trim()
        $number = 0
        if ([int]::TryParse($answer, [ref]$number) -and $number -ge 1 -and $number -le $Options.Count) {
            return $Options[$number - 1]
        }
        Write-Host "  pick a number from 1 to $($Options.Count)"
    }
}

# A text that passes $IsValid; asks again with $Hint otherwise. An empty answer gives $Default when there is one.
function Read-Text([string] $Prompt, [scriptblock] $IsValid = { $true }, [string] $Hint = '', [string] $Default = '') {
    $label = if ($Default) { "$Prompt [$Default]" } else { $Prompt }
    while ($true) {
        $answer = (Read-Host $label).Trim()
        if (-not $answer -and $Default) { $answer = $Default }
        if ($answer -and (& $IsValid $answer)) { return $answer }
        Write-Host "  $Hint"
    }
}

# Yes or no; an empty answer is no.
function Read-YesNo([string] $Prompt) {
    (Read-Host "$Prompt [y/N]").Trim() -match '^(y|yes|t|tak)$'
}
