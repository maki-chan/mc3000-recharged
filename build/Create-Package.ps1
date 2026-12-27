<#
.SYNOPSIS
Builds the command line program for one system, tries it out and packs it into an archive.

.EXAMPLE
pwsh build/Create-Package.ps1 -Runtime win-x64
#>
[CmdletBinding()]
param(
    # Must match the system that runs this script, because the finished program is started once.
    [Parameter(Mandatory)]
    [ValidateSet('win-x64', 'linux-x64', 'osx-arm64')]
    [string] $Runtime,

    # The version that the program has to report, for example 0.1.0. Any version is accepted if this is empty.
    [string] $ExpectedVersion
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

$root = Split-Path $PSScriptRoot
$project = Join-Path $root 'src/Mc3000Recharged.Cli/Mc3000Recharged.Cli.csproj'
$output = Join-Path $root 'artifacts'
$publishFolder = Join-Path $output "publish/$Runtime"
$isWindowsPackage = $Runtime.StartsWith('win')
$programName = $isWindowsPackage ? 'mc3000.exe' : 'mc3000'

if (Test-Path $publishFolder) {
    Remove-Item $publishFolder -Recurse
}

dotnet publish $project --configuration Release --runtime $Runtime --self-contained --output $publishFolder `
    -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:DebugType=embedded

$program = Join-Path $publishFolder $programName
$version = & $program --version

if ($ExpectedVersion -and $version -cne $ExpectedVersion) {
    throw "The program reports version $version instead of $ExpectedVersion."
}

& $program slots --simulate

# The archive contains one folder, so that extracting it does not scatter files.
$packageName = "mc3000-$version-$Runtime"
$stagingFolder = Join-Path $output "staging/$packageName"

if (Test-Path $stagingFolder) {
    Remove-Item $stagingFolder -Recurse
}

$licenseFolder = Join-Path $stagingFolder 'licenses'
New-Item $licenseFolder -ItemType Directory | Out-Null
Copy-Item $program, (Join-Path $root 'README.md'), (Join-Path $root 'LICENSE') $stagingFolder
Copy-Item (Join-Path $root 'licenses/*') $licenseFolder

# The program contains the .NET runtime, so its license has to be included too.
$runtimePacks = dotnet msbuild $project -target:ResolveFrameworkReferences -getItem:ResolvedRuntimePack `
    -p:RuntimeIdentifier=$Runtime -p:SelfContained=true | ConvertFrom-Json
$runtimePack = $runtimePacks.Items.ResolvedRuntimePack | Where-Object FrameworkName -EQ 'Microsoft.NETCore.App'
Copy-Item (Join-Path $runtimePack.PackageDirectory 'LICENSE.TXT') (Join-Path $licenseFolder 'dotnet.txt')
Copy-Item (Join-Path $runtimePack.PackageDirectory 'THIRD-PARTY-NOTICES.TXT') (Join-Path $licenseFolder 'dotnet-third-party.txt')

$packageFolder = Join-Path $output 'packages'
New-Item $packageFolder -ItemType Directory -Force | Out-Null

if ($isWindowsPackage) {
    $archive = Join-Path $packageFolder "$packageName.zip"
    Compress-Archive $stagingFolder $archive -Force
}
else {
    # Unlike zip files from PowerShell, tar keeps the permission to run the program.
    $archive = Join-Path $packageFolder "$packageName.tar.gz"

    # Otherwise tar on macOS may add a hidden ._ file for each file.
    $env:COPYFILE_DISABLE = '1'
    tar -czf $archive -C (Split-Path $stagingFolder) $packageName
}

Write-Host "Created $archive"
