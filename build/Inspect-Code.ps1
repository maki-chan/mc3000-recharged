<#
.SYNOPSIS
Checks the code with the inspections of Rider and fails if there are warnings or if a file was not checked.

.DESCRIPTION
Uses InspectCode from JetBrains, which NuGet downloads on the first run. It has its own license:
https://www.jetbrains.com/legal/docs/resharper/resharper_clt_license/

.EXAMPLE
pwsh build/Inspect-Code.ps1
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

$root = Split-Path $PSScriptRoot
$output = Join-Path $root 'artifacts/inspections'
$report = Join-Path $output 'report.sarif'

if (Test-Path $report) {
    Remove-Item $report
}

# The versions of the .NET SDK and of the tool depend on the current folder.
Push-Location $root

try {
    dotnet tool restore
    dotnet build

    # On its own, InspectCode takes the MSBuild of Visual Studio, which may be too old for the .NET SDK.
    $sdk = dotnet msbuild 'src/Mc3000Recharged.Core/Mc3000Recharged.Core.csproj' -getProperty:MSBuildBinPath

    # Personal settings of Rider are ignored, so that the result is the same on every computer.
    # Without --no-swea, it also reports every public member of the library that nothing uses yet.
    dotnet jb inspectcode 'Mc3000Recharged.slnx' --no-build --no-swea --no-updates --severity=WARNING --verbosity=INFO `
        '--disable-settings-layers=GlobalAll;GlobalPerProduct;SolutionPersonal;ProjectPersonal' `
        "--toolset-path=$(Join-Path $sdk 'MSBuild.dll')" "--caches-home=$(Join-Path $output 'caches')" "--output=$report" |
        Tee-Object -Variable log | Where-Object { $_ -and $_ -notlike 'Inspecting *' }

    $files = @(git -c core.quotePath=false ls-files --cached --others --exclude-standard '*.cs' | Where-Object { Test-Path $_ })
}
finally {
    Pop-Location
}

# InspectCode also succeeds if it cannot load a project, and just leaves out its files. It lists the others as
# "Inspecting <src>\<Project>\Folder\File.cs", with brackets around solution folders and projects.
$inspected = @($log) -like 'Inspecting *' -replace '^Inspecting |[<>]' -replace '\\', '/'
$missing = @($files | Where-Object { $_ -notin $inspected })

if ($missing.Count -gt 0) {
    $missing | ForEach-Object { Write-Host "Not checked: $_" }

    throw "InspectCode did not check $($missing.Count) of $($files.Count) files. Maybe it could not load a project."
}

# InspectCode also succeeds if it finds something, so the report decides.
$results = @((Get-Content $report -Raw | ConvertFrom-Json).runs | ForEach-Object results)

foreach ($result in $results) {
    $location = $result.locations[0].physicalLocation
    $file = $location.artifactLocation.uri
    $line = $location.region.startLine
    $message = "$($result.message.text) ($($result.ruleId))"
    Write-Host ($env:GITHUB_ACTIONS ? "::error file=$file,line=${line}::$message" : "${file}:${line}: $message")
}

if ($results.Count -gt 0) {
    throw "InspectCode checked $($files.Count) files and found $($results.Count) warnings."
}

Write-Host "InspectCode checked $($files.Count) files and found no warnings."
