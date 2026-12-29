<#
.SYNOPSIS
Creates the signed Windows packages of a release from the unsigned ones and updates the checksums.

.DESCRIPTION
GitHub builds the Windows packages without a signature, because the key for it stays with the maintainer. Their names end
with -unsigned. Download SHA256SUMS and these four packages from the draft of the release before. The downloads are not
changed. The signed packages have the same names without -unsigned, and are created in artifacts/signed. The new
SHA256SUMS next to them contains the checksums of all packages, signed and unsigned.

The certificate has to be in the personal certificates of Windows. With a certificate from Certum in the cloud, this is
the case while SimplySign Desktop is connected. This command shows the thumbprint:

Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert

The signed programs for x64 are started once with the simulated charger, so the window of the app appears briefly. The
programs for ARM64 do not run on x64, so only their signature is checked.

.EXAMPLE
pwsh build/Sign-WindowsPackages.ps1 -DownloadFolder ~/Downloads -Thumbprint 0123456789abcdef0123456789abcdef01234567
#>
[CmdletBinding()]
param(
    # Contains SHA256SUMS and the unsigned Windows packages. Packages for other systems may be missing.
    [Parameter(Mandatory)]
    [string] $DownloadFolder,

    # Selects the certificate. Its name could match several, for example an expired one and its successor.
    [Parameter(Mandatory)]
    [string] $Thumbprint,

    # Confirms when the programs were signed. Without this, the signature would become invalid with the certificate.
    [string] $TimestampServer = 'http://time.certum.pl',

    # Only for trying out this script with a certificate that Windows does not trust. Never publish the result.
    [switch] $AllowUntrustedCertificate
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

$root = Split-Path $PSScriptRoot
$output = Join-Path $root 'artifacts/signed'
$staging = Join-Path $root 'artifacts/signed-staging'

# The same as in Create-Package.ps1.
$unsignedSuffix = '-unsigned'

# How long the app has to run without ending by itself. A damaged program fails within the first seconds.
$appTestSeconds = 10

function New-EmptyFolder([string] $Path) {
    if (Test-Path $Path) {
        Remove-Item $Path -Recurse
    }

    New-Item $Path -ItemType Directory | Out-Null
}

function Get-Sha256([string] $Path) {
    return (Get-FileHash $Path -Algorithm SHA256).Hash.ToLowerInvariant()
}

function Find-SignTool {
    $pattern = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits/10/bin/10.*/x64/signtool.exe'
    $signTool = Get-Item $pattern -ErrorAction Ignore |
        Sort-Object { [version] $_.Directory.Parent.Name } |
        Select-Object -Last 1

    if (-not $signTool) {
        throw 'signtool.exe was not found. It is part of the Windows SDK, see CONTRIBUTING.md.'
    }

    return $signTool.FullName
}

# Returns the checksums by file name.
function Read-Checksums([string] $Path) {
    $checksums = @{}

    foreach ($line in Get-Content $Path) {
        if ($line -cnotmatch '^([0-9a-f]{64}) [ *]([^/\\]+)$') {
            throw "SHA256SUMS contains an unexpected line: $line"
        }

        $checksums[$Matches[2]] = $Matches[1]
    }

    return $checksums
}

# Returns the names of the signed packages, which are also the names of the folders inside them.
function Get-PackageNames {
    $cliPattern = "^mc3000-cli-(.+)-win-x64$unsignedSuffix\.zip$"
    $versions = @($checksums.Keys -cmatch $cliPattern -creplace $cliPattern, '$1')

    if ($versions.Count -ne 1) {
        throw "SHA256SUMS has to contain exactly one package mc3000-cli-<version>-win-x64$unsignedSuffix.zip."
    }

    foreach ($program in 'mc3000-cli', 'mc3000-recharged') {
        foreach ($runtime in 'win-x64', 'win-arm64') {
            $name = "$program-$($versions[0])-$runtime"
            $file = "$name$unsignedSuffix.zip"

            if (-not $checksums.ContainsKey($file)) {
                throw "$file is missing in SHA256SUMS."
            }

            if (-not (Test-Path (Join-Path $DownloadFolder $file))) {
                throw "$file is missing in the download folder."
            }

            $name
        }
    }
}

# Returns the path of the only program in the package. Its folder already gets the name of the signed package.
function Expand-Package([string] $Name) {
    Expand-Archive (Join-Path $DownloadFolder "$Name$unsignedSuffix.zip") $staging
    Rename-Item (Join-Path $staging "$Name$unsignedSuffix") $Name
    $programs = @(Get-ChildItem (Join-Path $staging $Name) -Filter '*.exe' -Recurse)

    if ($programs.Count -ne 1) {
        throw "$Name$unsignedSuffix.zip contains $($programs.Count) programs instead of one."
    }

    return $programs[0].FullName
}

function Assert-Signature([string] $Program) {
    if (-not $AllowUntrustedCertificate) {
        # /pa uses the rules for programs instead of those for drivers. /tw also fails if the timestamp is missing.
        & $signTool verify /pa /tw $Program | Out-Host
    }

    $signature = Get-AuthenticodeSignature $Program

    # Windows reports an untrusted certificate as an unknown error, but a changed program as a hash mismatch.
    $accepted = $AllowUntrustedCertificate ? @('Valid', 'UnknownError') : @('Valid')

    if ($signature.Status -notin $accepted) {
        throw "The signature of $Program is not valid: $($signature.StatusMessage)"
    }

    if ($signature.SignerCertificate.Thumbprint -ne $certificate.Thumbprint) {
        throw "$Program was signed with a different certificate."
    }

    if (-not $signature.TimeStamperCertificate) {
        throw "The signature of $Program has no timestamp."
    }
}

function Test-Cli([string] $Program, [string] $ExpectedVersion) {
    $version = & $Program --version

    if ($version -cne $ExpectedVersion) {
        throw "The command line program has version $version instead of $ExpectedVersion."
    }

    & $Program slots --simulate | Out-Host
}

# Only checks that the app keeps running, not what its window shows. The simulated charger keeps real ones untouched.
function Test-App([string] $Program) {
    $process = Start-Process $Program '--simulate' -PassThru

    if ($process.WaitForExit($appTestSeconds * 1000)) {
        throw "The app ended by itself with exit code $($process.ExitCode)."
    }

    $process.Kill()
    $process.WaitForExit()
    Write-Host "The app was still running after $appTestSeconds seconds."
}

if (-not $IsWindows) {
    throw 'Windows programs can only be signed on Windows.'
}

$signTool = Find-SignTool

# Copying the thumbprint from the certificate dialog of Windows may add spaces and invisible characters.
$cleanThumbprint = $Thumbprint -replace '[^0-9A-Fa-f]'
$certificate = Get-ChildItem Cert:\CurrentUser\My | Where-Object Thumbprint -EQ $cleanThumbprint

if (-not $certificate) {
    throw "There is no certificate with the thumbprint $cleanThumbprint. Is SimplySign Desktop connected?"
}

$checksums = Read-Checksums (Join-Path $DownloadFolder 'SHA256SUMS')

foreach ($file in $checksums.Keys) {
    $path = Join-Path $DownloadFolder $file

    if ((Test-Path $path) -and (Get-Sha256 $path) -cne $checksums[$file]) {
        throw "$file does not match its checksum. Download it again."
    }
}

$names = @(Get-PackageNames)

New-EmptyFolder $staging
New-EmptyFolder $output

$programs = [ordered]@{}

foreach ($name in $names) {
    $programs[$name] = Expand-Package $name
}

# All in one call, so that a PIN has to be entered as rarely as possible.
& $signTool sign /sha1 $certificate.Thumbprint /fd sha256 /tr $TimestampServer /td sha256 $programs.Values | Out-Host

foreach ($program in $programs.Values) {
    Assert-Signature $program
}

foreach ($name in $names -clike '*-win-x64') {
    if ($name -cmatch '^mc3000-cli-(.+)-win-x64$') {
        Test-Cli $programs[$name] $Matches[1]
    }
    else {
        Test-App $programs[$name]
    }
}

foreach ($name in $names) {
    # The same way as in Create-Package.ps1.
    $archive = Join-Path $output "$name.zip"
    Compress-Archive (Join-Path $staging $name) $archive
    $checksums["$name.zip"] = Get-Sha256 $archive
}

# The same format as from sha256sum on GitHub, which uses line feeds on every system.
$lines = $checksums.Keys | Sort-Object | ForEach-Object { "$($checksums[$_])  $_`n" }
[IO.File]::WriteAllText((Join-Path $output 'SHA256SUMS'), -join $lines)

Remove-Item $staging -Recurse

if ($AllowUntrustedCertificate) {
    Write-Warning 'These packages are only for testing. Do not publish them.'
}

Write-Host "Created the signed packages and SHA256SUMS in $output"
