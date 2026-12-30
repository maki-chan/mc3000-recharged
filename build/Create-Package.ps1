<#
.SYNOPSIS
Builds the desktop app and the command line program for one system, tries them out and packs each into an archive.

.DESCRIPTION
The app is started with the simulated charger for a few seconds, so its window appears briefly. On Linux without a
screen, this needs xvfb-run.

.EXAMPLE
pwsh build/Create-Package.ps1 -Runtime win-x64
#>
[CmdletBinding()]
param(
    # Must match the system that runs this script, because the finished programs are started once.
    [Parameter(Mandatory)]
    [ValidateSet('win-x64', 'win-arm64', 'linux-x64', 'linux-arm64', 'osx-arm64')]
    [string] $Runtime,

    # The version that the programs have to report, for example 0.1.0. Any version is accepted if this is empty.
    [string] $ExpectedVersion
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

# Otherwise, the build tools of Avalonia send usage data.
$env:AVALONIA_TELEMETRY_OPTOUT = '1'

$root = Split-Path $PSScriptRoot
$output = Join-Path $root 'artifacts'
$packageFolder = Join-Path $output 'packages'
$isWindowsPackage = $Runtime.StartsWith('win')
$isMacPackage = $Runtime.StartsWith('osx')
$extension = $isWindowsPackage ? '.exe' : ''

# Users should download the packages that Sign-WindowsPackages.ps1 creates from these, which have the usual names.
$nameSuffix = $isWindowsPackage ? '-unsigned' : ''

# How long the app has to run without ending by itself. Missing libraries make it fail within the first seconds.
$appTestSeconds = 10

function New-EmptyFolder([string] $Path) {
    if (Test-Path $Path) {
        Remove-Item $Path -Recurse
    }

    New-Item $Path -ItemType Directory | Out-Null
}

# Returns the path of the finished program, which is a single file.
function Publish-Program([string] $Project, [string] $Name) {
    $folder = Join-Path $output "publish/$Name-$Runtime"
    New-EmptyFolder $folder

    dotnet publish $Project --configuration Release --runtime $Runtime --self-contained --output $folder `
        -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:DebugType=embedded | Out-Host

    return Join-Path $folder "$Name$extension"
}

function Assert-Version([string] $Name, [string] $Version) {
    if ($ExpectedVersion -and $Version -cne $ExpectedVersion) {
        throw "$Name has version $Version instead of $ExpectedVersion."
    }
}

# Only checks that the app keeps running, not what its window shows. Close the app before, because a second one only says that it is
# already open. The simulated charger keeps real ones untouched.
function Test-App([string] $Program) {
    $arguments = @('--simulate')

    if ($IsLinux -and -not $env:DISPLAY) {
        $arguments = @('--auto-servernum', $Program) + $arguments
        $Program = 'xvfb-run'
    }

    $process = Start-Process $Program $arguments -PassThru

    if ($process.WaitForExit($appTestSeconds * 1000)) {
        throw "The app ended by itself with exit code $($process.ExitCode)."
    }

    # Includes the child processes, because xvfb-run starts the app as one.
    $process.Kill($true)
    $process.WaitForExit()
    Write-Host "The app was still running after $appTestSeconds seconds."
}

# macOS only treats a folder with this structure as an app. Without it, a double click would open a terminal.
function New-MacApp([string] $Program, [string] $Version, [string] $Folder) {
    $app = Join-Path $Folder 'MC3000 Recharged.app'
    $programFolder = Join-Path $app 'Contents/MacOS'
    New-Item $programFolder -ItemType Directory | Out-Null
    Copy-Item $Program $programFolder

    # macOS allows no suffix such as -beta.1 here.
    $numericVersion = $Version.Split('-')[0]
    $properties = (Get-Content (Join-Path $PSScriptRoot 'Info.plist') -Raw).Replace('{NumericVersion}', $numericVersion)
    Set-Content (Join-Path $app 'Contents/Info.plist') $properties -NoNewline

    # Macs with Apple chips only start signed programs. This signature contains no identity, so macOS still warns.
    codesign --force --sign - $app | Out-Host
    codesign --verify --strict $app | Out-Host

    return $app
}

# The archive contains one folder, so that extracting it does not scatter files.
function New-StagingFolder([string] $PackageName, [string] $Project, [string] $LicenseGroup) {
    $folder = Join-Path $output "staging/$PackageName"
    New-EmptyFolder $folder
    Copy-Item (Join-Path $root 'README.md'), (Join-Path $root 'LICENSE') $folder

    $licenseFolder = Join-Path $folder 'licenses'
    New-Item $licenseFolder -ItemType Directory | Out-Null
    Copy-Item (Join-Path $root 'licenses/shared/*'), (Join-Path $root "licenses/$LicenseGroup/*") $licenseFolder

    # The programs contain the .NET runtime, so its license has to be included too.
    $runtimePacks = dotnet msbuild $Project -target:ResolveFrameworkReferences -getItem:ResolvedRuntimePack `
        -p:RuntimeIdentifier=$Runtime -p:SelfContained=true | ConvertFrom-Json
    $runtimePack = $runtimePacks.Items.ResolvedRuntimePack | Where-Object FrameworkName -EQ 'Microsoft.NETCore.App'
    Copy-Item (Join-Path $runtimePack.PackageDirectory 'LICENSE.TXT') (Join-Path $licenseFolder 'dotnet.txt')
    Copy-Item (Join-Path $runtimePack.PackageDirectory 'THIRD-PARTY-NOTICES.TXT') (Join-Path $licenseFolder 'dotnet-third-party.txt')

    return $folder
}

function Compress-Package([string] $Folder) {
    $name = Split-Path $Folder -Leaf

    if ($isWindowsPackage) {
        $archive = Join-Path $packageFolder "$name.zip"
        Compress-Archive $Folder $archive -Force
    }
    else {
        # Unlike zip files from PowerShell, tar keeps the permission to run the program.
        $archive = Join-Path $packageFolder "$name.tar.gz"

        # Otherwise tar on macOS may add a hidden ._ file for each file.
        $env:COPYFILE_DISABLE = '1'
        tar -czf $archive -C (Split-Path $Folder) $name
    }

    Write-Host "Created $archive"
}

# Packages of an earlier version would otherwise be uploaded too.
New-EmptyFolder $packageFolder

$cliProject = Join-Path $root 'src/Mc3000Recharged.Cli/Mc3000Recharged.Cli.csproj'
$cli = Publish-Program $cliProject 'mc3000-cli'
$version = & $cli --version
Assert-Version 'The command line program' $version
& $cli slots --simulate

$cliFolder = New-StagingFolder "mc3000-cli-$version-$Runtime$nameSuffix" $cliProject 'cli'
Copy-Item $cli $cliFolder
Compress-Package $cliFolder

$appProject = Join-Path $root 'src/Mc3000Recharged.App/Mc3000Recharged.App.csproj'
$app = Publish-Program $appProject 'mc3000'

# The app cannot print its version, so it is read from the assembly that was packed into the program.
$appAssembly = Join-Path $root "src/Mc3000Recharged.App/bin/Release/net11.0/$Runtime/mc3000.dll"
$appVersion = [Diagnostics.FileVersionInfo]::GetVersionInfo($appAssembly).ProductVersion.Split('+')[0]
Assert-Version 'The app' $appVersion

$appFolder = New-StagingFolder "mc3000-recharged-$appVersion-$Runtime$nameSuffix" $appProject 'app'

if ($isMacPackage) {
    $macApp = New-MacApp $app $appVersion $appFolder
    Test-App (Join-Path $macApp 'Contents/MacOS/mc3000')
}
else {
    Copy-Item $app $appFolder
    Test-App (Join-Path $appFolder "mc3000$extension")
}

Compress-Package $appFolder
