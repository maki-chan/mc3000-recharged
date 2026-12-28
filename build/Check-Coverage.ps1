<#
.SYNOPSIS
Runs all tests, measures which code they reach, and fails if the library is not covered well enough.

.DESCRIPTION
The limits of the library are fixed. The other projects only cause a warning, so that a reviewer takes another look.
The readable report is written to artifacts/coverage/report/index.html.

.EXAMPLE
pwsh build/Check-Coverage.ps1
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

# Name is the name of the assembly. Only the projects with Required let the check fail.
$projects = @(
    @{ Name = 'Mc3000Recharged.Core'; Title = 'Core'; Lines = 95; Branches = 90; Required = $true }
    @{ Name = 'mc3000'; Title = 'CLI'; Lines = 85; Branches = 80; Required = $false }
    @{ Name = 'Mc3000Recharged.App'; Title = 'App'; Lines = 85; Branches = 80; Required = $false }
)

# These classes need a real charger, so no test can reach them. Name each class on its own instead of using a pattern,
# so that no other class is left out by accident.
$usbClasses = @(
    'Mc3000Recharged.Core.Transport.HidChargerDevice'
    'Mc3000Recharged.Core.Transport.HidChargerTransport'
)

function Get-Percentage([object[]] $Classes, [string] $Covered, [string] $Total) {
    $sum = ($Classes | Measure-Object -Property $Total -Sum).Sum

    return $sum -eq 0 ? 100 : 100 * ($Classes | Measure-Object -Property $Covered -Sum).Sum / $sum
}

function Get-Coverage([object[]] $Classes) {
    return @{
        Lines = Get-Percentage $Classes 'coveredlines' 'coverablelines'
        Branches = Get-Percentage $Classes 'coveredbranches' 'totalbranches'
    }
}

# Rounds down, so that a value just below its limit does not look as if it had reached it.
function Format-Percentage([double] $Value) {
    return ([Math]::Floor($Value * 10) / 10).ToString('0.0', [cultureinfo]::InvariantCulture) + ' %'
}

$root = Split-Path $PSScriptRoot
$output = Join-Path $root 'artifacts/coverage'
$results = Join-Path $output 'results'
$report = Join-Path $output 'report'

# Every run adds a new folder with results, and old ones would be counted too.
if (Test-Path $output) {
    Remove-Item $output -Recurse
}

# The versions of the .NET SDK and of the tool depend on the current folder.
Push-Location $root

try {
    dotnet tool restore
    dotnet test '--collect:XPlat Code Coverage' --results-directory $results

    # The code that the compiler generates for the settings of the app is not on the disk, so the report cannot show it.
    dotnet reportgenerator "-reports:$results/*/coverage.cobertura.xml" "-targetdir:$report" '-reporttypes:Html;JsonSummary' `
        '-title:MC3000 Recharged' '-verbosity:Warning' | Where-Object { $_ -notlike '*.g.cs*does not exist (any more).' }
}
finally {
    Pop-Location
}

$assemblies = (Get-Content (Join-Path $report 'Summary.json') -Raw | ConvertFrom-Json).coverage.assemblies
$table = @('| Project | Lines | Branches | Limit |', '| --- | --- | --- | --- |')
$failures = @()

foreach ($project in $projects) {
    $classes = @(($assemblies | Where-Object name -CEQ $project.Name).classesinassembly)

    if ($classes.Count -eq 0) {
        throw "The report does not contain $($project.Name)."
    }

    $title = $project.Title

    if ($project.Required) {
        $missing = @($usbClasses | Where-Object { $_ -cnotin $classes.name })

        if ($missing.Count -gt 0) {
            throw "Not found, maybe renamed: $($missing -join ', '). Update the list in this script."
        }

        $all = Get-Coverage $classes
        $table += "| $title in total (only for information) | $(Format-Percentage $all.Lines) | $(Format-Percentage $all.Branches) | |"
        $classes = @($classes | Where-Object name -CNotIn $usbClasses)
        $title += ' without USB access (checked)'
    }

    $coverage = Get-Coverage $classes
    $lines = Format-Percentage $coverage.Lines
    $branches = Format-Percentage $coverage.Branches
    $limit = "$($project.Lines) % / $($project.Branches) %"
    $table += "| $title | $lines | $branches | $limit, $($project.Required ? 'required' : 'warning only') |"

    if ($coverage.Lines -ge $project.Lines -and $coverage.Branches -ge $project.Branches) {
        continue
    }

    $message = "${title}: the tests cover $lines of the lines and $branches of the branches, but the limit is $limit."
    $level = $project.Required ? 'error' : 'warning'
    Write-Host ($env:GITHUB_ACTIONS ? "::$level title=Code coverage::$message" : "${level}: $message")

    if ($project.Required) {
        $failures += $message
    }
}

$table | ForEach-Object { Write-Host $_ }

if ($env:GITHUB_STEP_SUMMARY) {
    @('## Code coverage', '') + $table | Add-Content $env:GITHUB_STEP_SUMMARY
}

if ($failures.Count -gt 0) {
    throw 'The tests do not cover enough of the code.'
}
