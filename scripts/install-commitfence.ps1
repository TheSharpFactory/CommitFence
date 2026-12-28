#Requires -Version 7.1
<#
.SYNOPSIS
Installs the CommitFence command-line tool from GitHub Releases.

.DESCRIPTION
Downloads the CommitFence CLI release for Windows x64 or Windows arm64,
verifies SHA256SUMS.txt with CommitFence's public key, checks the archive's
SHA-256 checksum, unpacks it, appends the folder to
GITHUB_PATH when set, and prints the install folder and reported version.

The CLI needs the .NET 11 runtime (a .NET 11 SDK includes it) for the same
architecture as Windows. To review C# code it also needs the .NET SDK (for its
reference assemblies) and Git. When .NET is in a folder of its own choosing, set
DOTNET_ROOT to that folder. The new CLI is started once before it replaces
anything; if it cannot start, nothing is installed and an earlier install stays
as it was.

.PARAMETER Version
Optional release version (for example 1.0.0.8). Defaults to the latest release.

.PARAMETER InstallDir
Optional target folder. Defaults to $env:RUNNER_TEMP\commitfence when
RUNNER_TEMP is set, or $HOME\.commitfence otherwise.

.PARAMETER SourceDir
Optional local folder containing SHA256SUMS.txt, SHA256SUMS.txt.sig, and the
release archive, used instead of downloading from GitHub.
#>
[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [string]$Version = '',

    [Parameter(Position = 1)]
    [Alias('Dir', 'TargetFolder')]
    [string]$InstallDir = '',

    [string]$SourceDir = ''
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

$releaseBase = 'https://github.com/TheSharpFactory/CommitFence/releases'

$publicKeyPem = @'
-----BEGIN PUBLIC KEY-----
MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEdAF38ZXsmQZFsN2qojcLUpeG+RYX
2kKxAV7mX8iIBP1Ak74cR9CP9eKFpDwNTwdimBkzkLpGyGBRZ67Q3EYlDg==
-----END PUBLIC KEY-----
'@

function Get-PackageName {
    $onWindows = [System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform(
        [System.Runtime.InteropServices.OSPlatform]::Windows
    )
    $arch = [System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture

    if ($onWindows -and $arch -eq [System.Runtime.InteropServices.Architecture]::X64) {
        return 'commitfence-cli-win-x64.zip'
    }
    if ($onWindows -and $arch -eq [System.Runtime.InteropServices.Architecture]::Arm64) {
        return 'commitfence-cli-win-arm64.zip'
    }

    $osDescription = [System.Runtime.InteropServices.RuntimeInformation]::OSDescription
    throw "No CommitFence CLI download is available for this system ($osDescription / $arch). Supported systems: Windows x64, Windows arm64 (use install-commitfence.sh on Linux and macOS)."
}

function Resolve-BaseUrl {
    param([string]$RequestedVersion)

    $trimmed = if ($null -eq $RequestedVersion) { '' } else { $RequestedVersion.Trim() }
    if ([string]::IsNullOrEmpty($trimmed) -or [string]::Equals($trimmed, 'latest', [System.StringComparison]::OrdinalIgnoreCase)) {
        return "$releaseBase/latest/download"
    }

    if ($trimmed.StartsWith('v', [System.StringComparison]::OrdinalIgnoreCase)) {
        $trimmed = $trimmed.Substring(1)
    }

    if ($trimmed -notmatch '^[0-9]+(\.[0-9]+)*$') {
        throw "Invalid version '$RequestedVersion'. Expected a version like 1.0.0.8."
    }

    return "$releaseBase/download/v$trimmed"
}

function Resolve-TargetDir {
    param([string]$RequestedDir)

    if (-not [string]::IsNullOrWhiteSpace($RequestedDir)) {
        return $RequestedDir
    }
    if (-not [string]::IsNullOrWhiteSpace($env:RUNNER_TEMP)) {
        return (Join-Path $env:RUNNER_TEMP 'commitfence')
    }
    if (-not [string]::IsNullOrWhiteSpace($HOME)) {
        return (Join-Path $HOME '.commitfence')
    }

    throw 'No target folder was given, and neither RUNNER_TEMP nor HOME is set.'
}

function Get-ReleaseFile {
    param(
        [string]$FileName,
        [string]$DestinationPath,
        [string]$BaseUrl,
        [string]$LocalSourceDir
    )

    if (-not [string]::IsNullOrWhiteSpace($LocalSourceDir)) {
        $localPath = Join-Path $LocalSourceDir $FileName
        if (-not (Test-Path -LiteralPath $localPath -PathType Leaf)) {
            throw "Missing local release file: $localPath."
        }
        Copy-Item -LiteralPath $localPath -Destination $DestinationPath -Force
        return
    }

    $uri = "$BaseUrl/$FileName"
    try {
        Invoke-WebRequest -Uri $uri -OutFile $DestinationPath | Out-Null
    }
    catch {
        throw "Failed to download ${uri}: $($_.Exception.Message)"
    }
}

function Test-ChecksumsSignature {
    param(
        [byte[]]$ChecksumsBytes,
        [byte[]]$SignatureBytes,
        [string]$KeyPem
    )

    $ecdsa = [System.Security.Cryptography.ECDsa]::Create()
    try {
        $ecdsa.ImportFromPem($KeyPem)
        try {
            return $ecdsa.VerifyData(
                $ChecksumsBytes,
                $SignatureBytes,
                [System.Security.Cryptography.HashAlgorithmName]::SHA256,
                [System.Security.Cryptography.DSASignatureFormat]::Rfc3279DerSequence
            )
        }
        catch [System.Security.Cryptography.CryptographicException] {
            return $false
        }
    }
    finally {
        $ecdsa.Dispose()
    }
}

function Find-ExpectedHash {
    param(
        [string]$ChecksumsText,
        [string]$PackageName
    )

    foreach ($rawLine in ($ChecksumsText -split "`n")) {
        $line = $rawLine.Trim()
        if ([string]::IsNullOrEmpty($line)) {
            continue
        }

        $parts = $line -split '\s+', 2
        if ($parts.Length -ne 2) {
            continue
        }

        $hash = $parts[0]
        $name = $parts[1].TrimStart('*')
        if ([string]::Equals($name, $PackageName, [System.StringComparison]::Ordinal) -and ($hash -match '^[0-9a-fA-F]{64}$')) {
            return $hash.ToLowerInvariant()
        }
    }

    return $null
}

function Test-ProgramStart {
    param([string]$ProgramPath)

    # what the program writes to the error stream is its answer here, not an error of this script
    $ErrorActionPreference = 'Continue'
    $PSNativeCommandUseErrorActionPreference = $false
    try {
        $output = (& $ProgramPath --version 2>&1 | ForEach-Object { "$_" } | Out-String).Trim()
        $started = $LASTEXITCODE -eq 0 -and -not [string]::IsNullOrWhiteSpace($output)
    }
    catch {
        $output = $_.Exception.Message
        $started = $false
    }

    return [pscustomobject]@{ Started = $started; Output = $output }
}

function Get-StartProblem {
    param(
        [string]$ProgramOutput,
        [string]$TargetDir
    )

    $runtimes = @()
    if (Get-Command -Name 'dotnet' -CommandType Application -ErrorAction SilentlyContinue) {
        $runtimes = @(& dotnet --list-runtimes 2>$null | Where-Object { $_.StartsWith('Microsoft.NETCore.App ', [System.StringComparison]::Ordinal) })
    }
    $runtimeList = if ($runtimes.Count -eq 0) { 'none found by the dotnet command on PATH' } else { $runtimes -join "`n" }
    $dotnetRoot = if ([string]::IsNullOrWhiteSpace($env:DOTNET_ROOT)) { 'not set' } else { $env:DOTNET_ROOT }
    $arch = [System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString().ToLowerInvariant()
    $programLines = (@($ProgramOutput -split "`r?`n") | Select-Object -First 6) -join "`n"

    return @(
        "The new CommitFence CLI cannot start on this machine. Nothing was installed and $TargetDir was left as it was."
        "It needs the .NET 11 runtime (Microsoft.NETCore.App 11.x) for Windows $arch. The .NET 11 SDK includes it:"
        'https://dotnet.microsoft.com/download/dotnet/11.0'
        'If .NET 11 is not in its usual folder (Program Files\dotnet), set DOTNET_ROOT to the folder that holds dotnet.exe'
        'and run this script again. CommitFence needs the same DOTNET_ROOT every time it runs.'
        "DOTNET_ROOT: $dotnetRoot"
        ".NET runtimes: $runtimeList"
        "The program said: $programLines"
    ) -join "`n"
}

$stagingDir = ''
$probeDir = ''
$createdTarget = ''
$installed = $false

try {
    $packageName = Get-PackageName
    $baseUrl = Resolve-BaseUrl -RequestedVersion $Version
    $targetDir = Resolve-TargetDir -RequestedDir $InstallDir

    $stagingDir = Join-Path ([System.IO.Path]::GetTempPath()) ('commitfence-install-' + [System.Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $stagingDir -Force | Out-Null

    $sumsPath = Join-Path $stagingDir 'SHA256SUMS.txt'
    $sigPath = Join-Path $stagingDir 'SHA256SUMS.txt.sig'

    Get-ReleaseFile -FileName 'SHA256SUMS.txt' -DestinationPath $sumsPath -BaseUrl $baseUrl -LocalSourceDir $SourceDir
    Get-ReleaseFile -FileName 'SHA256SUMS.txt.sig' -DestinationPath $sigPath -BaseUrl $baseUrl -LocalSourceDir $SourceDir

    $checksumsBytes = [System.IO.File]::ReadAllBytes($sumsPath)
    $signatureBytes = [System.IO.File]::ReadAllBytes($sigPath)

    if (-not (Test-ChecksumsSignature -ChecksumsBytes $checksumsBytes -SignatureBytes $signatureBytes -KeyPem $publicKeyPem)) {
        throw 'Signature verification failed for SHA256SUMS.txt. Nothing was installed.'
    }

    $checksumsText = [System.Text.Encoding]::UTF8.GetString($checksumsBytes)
    $expectedHash = Find-ExpectedHash -ChecksumsText $checksumsText -PackageName $packageName
    if ([string]::IsNullOrEmpty($expectedHash)) {
        throw "No SHA-256 checksum for $packageName was found in the signed SHA256SUMS.txt. Nothing was installed."
    }

    $archivePath = Join-Path $stagingDir $packageName
    Get-ReleaseFile -FileName $packageName -DestinationPath $archivePath -BaseUrl $baseUrl -LocalSourceDir $SourceDir

    $actualHash = (Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash.ToLowerInvariant()
    if (-not [string]::Equals($actualHash, $expectedHash, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "SHA-256 checksum mismatch for $packageName (expected $expectedHash, got $actualHash). Nothing was installed."
    }

    $unpackDir = Join-Path $stagingDir 'unpacked'
    Expand-Archive -LiteralPath $archivePath -DestinationPath $unpackDir -Force

    if (-not (Test-Path -LiteralPath (Join-Path $unpackDir 'commitfence.exe') -PathType Leaf)) {
        throw 'The unpacked archive does not contain commitfence.exe. Nothing was installed.'
    }

    $isNewTarget = -not (Test-Path -LiteralPath $targetDir)
    New-Item -ItemType Directory -Path $targetDir -Force | Out-Null
    $resolvedDir = (Resolve-Path -LiteralPath $targetDir).Path
    if ($isNewTarget) {
        $createdTarget = $resolvedDir
    }

    # The new CLI is staged inside the target folder and started once there, the way it will run after the install,
    # before anything already installed is replaced.
    $probeDir = Join-Path $resolvedDir ('.commitfence-install-' + [System.Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $probeDir | Out-Null
    Get-ChildItem -LiteralPath $unpackDir -Force | Copy-Item -Destination $probeDir -Recurse -Force

    $probe = Test-ProgramStart -ProgramPath (Join-Path $probeDir 'commitfence.exe')
    if (-not $probe.Started) {
        throw (Get-StartProblem -ProgramOutput $probe.Output -TargetDir $resolvedDir)
    }

    # The program goes first: when it cannot be replaced (an older copy is running), the earlier install is still whole.
    $exePath = Join-Path $resolvedDir 'commitfence.exe'
    try {
        [System.IO.File]::Move((Join-Path $probeDir 'commitfence.exe'), $exePath, $true)
    }
    catch {
        throw "Cannot replace $exePath. Close every running commitfence and try again. Nothing was installed. $($_.Exception.Message)"
    }
    $installed = $true

    # Remove the previous licenses folder before moving the new one so stale files do not remain.
    $existingLicenses = Join-Path $resolvedDir 'licenses'
    if (Test-Path -LiteralPath $existingLicenses) {
        Remove-Item -LiteralPath $existingLicenses -Recurse -Force
    }

    Get-ChildItem -LiteralPath $probeDir -Force | Move-Item -Destination $resolvedDir -Force

    $final = Test-ProgramStart -ProgramPath $exePath
    if (-not $final.Started) {
        throw "Installed to $resolvedDir, but running commitfence.exe --version failed: $($final.Output)"
    }

    if (-not [string]::IsNullOrWhiteSpace($env:GITHUB_PATH)) {
        Add-Content -LiteralPath $env:GITHUB_PATH -Value $resolvedDir -Encoding utf8
    }

    Write-Output "Installed CommitFence $($final.Output) to $resolvedDir"
}
catch {
    [Console]::Error.WriteLine("Error: $($_.Exception.Message)")
    exit 1
}
finally {
    if (-not [string]::IsNullOrWhiteSpace($probeDir) -and (Test-Path -LiteralPath $probeDir)) {
        Remove-Item -LiteralPath $probeDir -Recurse -Force -ErrorAction SilentlyContinue
    }
    # a folder this run created for an install that did not happen is removed again, when it is still empty
    if (-not $installed -and -not [string]::IsNullOrWhiteSpace($createdTarget) -and
        @(Get-ChildItem -LiteralPath $createdTarget -Force -ErrorAction SilentlyContinue).Count -eq 0) {
        Remove-Item -LiteralPath $createdTarget -Force -ErrorAction SilentlyContinue
    }
    if (-not [string]::IsNullOrWhiteSpace($stagingDir) -and (Test-Path -LiteralPath $stagingDir)) {
        Remove-Item -LiteralPath $stagingDir -Recurse -Force -ErrorAction SilentlyContinue
    }
}
