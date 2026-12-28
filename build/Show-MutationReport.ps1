<#
.SYNOPSIS
Lists the changes that Stryker made to the library and that no test noticed, and fails if there are too many.

.DESCRIPTION
Reads the report that the workflow mutation.yml creates in artifacts/mutation. On GitHub, the list is also added to the
summary of the run. The limits are the thresholds in stryker-config.json: a score below "high" causes a warning, and a
score below "low" lets the check fail.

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

# Stryker copies the thresholds from its configuration into the report.
$warningLimit = $report.thresholds.high
$failureLimit = $report.thresholds.low

if ($null -eq $warningLimit -or $null -eq $failureLimit) {
    throw 'The report does not contain the thresholds.'
}

$score = 100 * $detected / $total

# Rounds down, so that a value just below its limit does not look as if it had reached it.
$scoreText = ([Math]::Floor($score * 10) / 10).ToString('0.0', [cultureinfo]::InvariantCulture) + ' %'
$summary = @(
    "The tests noticed $detected of $total changes ($scoreText)."
    "Below $warningLimit % there is a warning, and below $failureLimit % the check fails."
)

if ($missed.Count -gt 0) {
    $summary += '', '| Not noticed | Change | Code |', '| --- | --- | --- |' + $missed
}

$summary | ForEach-Object { Write-Host $_ }

if ($env:GITHUB_STEP_SUMMARY) {
    @('## Mutation testing', '') + $summary | Add-Content $env:GITHUB_STEP_SUMMARY
}

if ($score -ge $warningLimit) {
    return
}

$hasFailed = $score -lt $failureLimit
$level = $hasFailed ? 'error' : 'warning'
$limit = $hasFailed ? $failureLimit : $warningLimit
$message = "The tests noticed only $scoreText of the changes, but the limit is $limit %. The summary lists the others."
Write-Host ($env:GITHUB_ACTIONS ? "::$level title=Mutation testing::$message" : "${level}: $message")

if ($hasFailed) {
    throw 'The tests do not notice enough of the changes.'
}
