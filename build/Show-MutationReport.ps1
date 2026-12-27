<#
.SYNOPSIS
Lists the changes that Stryker made to the library and that no test noticed.

.DESCRIPTION
Reads the report that the workflow mutation.yml creates in artifacts/mutation. On GitHub, the list is also added to the
summary of the run.

.EXAMPLE
pwsh build/Show-MutationReport.ps1
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'

$root = Split-Path $PSScriptRoot
$report = Get-Content (Join-Path $root 'artifacts/mutation/reports/mutation-report.json') -Raw | ConvertFrom-Json -AsHashtable
$detected = 0
$missed = @()

foreach ($path in $report.files.Keys | Sort-Object) {
    $file = $report.files[$path]
    $lines = $file.source -split '\r?\n'

    foreach ($mutant in $file.mutants) {
        # A test that hangs because of the change has noticed it too. All other states say nothing about the tests.
        if ($mutant.status -in 'Killed', 'Timeout') {
            $detected++
        }
        elseif ($mutant.status -in 'Survived', 'NoCoverage') {
            $line = $mutant.location.start.line
            $code = $lines[$line - 1].Trim() -replace '\|', '\|'
            $missed += "| $(Split-Path $path -Leaf):$line | $($mutant.mutatorName) | ``$code`` |"
        }
    }
}

$total = $detected + $missed.Count

if ($total -eq 0) {
    throw 'Stryker did not test any change, so its configuration must be wrong.'
}

$score = (100 * $detected / $total).ToString('0.0', [cultureinfo]::InvariantCulture)
$summary = @("The tests noticed $detected of $total changes ($score %).")

if ($missed.Count -gt 0) {
    $summary += '', '| Not noticed | Change | Code |', '| --- | --- | --- |' + $missed
}

$summary | ForEach-Object { Write-Host $_ }

if ($env:GITHUB_STEP_SUMMARY) {
    @('## Mutation testing', '') + $summary | Add-Content $env:GITHUB_STEP_SUMMARY
}
