#Requires -Version 7.1
<#
.SYNOPSIS
Installs the CommitFence command-line tool from GitHub Releases.

.DESCRIPTION
Downloads the CommitFence CLI release for Windows x64 or Windows arm64,
verifies SHA256SUMS.txt with CommitFence's public key, checks the archive's
SHA-256 checksum, unpacks it with its analyzers folder, appends the folder to
GITHUB_PATH when set, and prints the install folder and reported version.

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

$stagingDir = ''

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
    if (-not (Test-Path -LiteralPath (Join-Path $unpackDir 'analyzers') -PathType Container)) {
        throw 'The unpacked archive does not contain the analyzers folder. Nothing was installed.'
    }

    New-Item -ItemType Directory -Path $targetDir -Force | Out-Null
    $resolvedDir = (Resolve-Path -LiteralPath $targetDir).Path

    # Remove previous subdirectories before copying so stale analyzer files do not remain.
    foreach ($subDirName in @('analyzers', 'licenses')) {
        $existingSubDir = Join-Path $resolvedDir $subDirName
        if (Test-Path -LiteralPath $existingSubDir) {
            Remove-Item -LiteralPath $existingSubDir -Recurse -Force
        }
    }

    Get-ChildItem -LiteralPath $unpackDir -Force | Copy-Item -Destination $resolvedDir -Recurse -Force

    $exePath = Join-Path $resolvedDir 'commitfence.exe'
    $analyzersPath = Join-Path $resolvedDir 'analyzers'
    if (-not (Test-Path -LiteralPath $exePath -PathType Leaf) -or -not (Test-Path -LiteralPath $analyzersPath -PathType Container)) {
        throw "Installation into $resolvedDir did not leave commitfence.exe and analyzers in place."
    }

    if (-not [string]::IsNullOrWhiteSpace($env:GITHUB_PATH)) {
        Add-Content -LiteralPath $env:GITHUB_PATH -Value $resolvedDir -Encoding utf8
    }

    $reportedVersion = (& $exePath --version | Out-String).Trim()
    if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($reportedVersion)) {
        throw "Installed to $resolvedDir, but running commitfence.exe --version failed."
    }

    Write-Output "Installed CommitFence $reportedVersion to $resolvedDir"
}
catch {
    [Console]::Error.WriteLine("Error: $($_.Exception.Message)")
    exit 1
}
finally {
    if (-not [string]::IsNullOrWhiteSpace($stagingDir) -and (Test-Path -LiteralPath $stagingDir)) {
        Remove-Item -LiteralPath $stagingDir -Recurse -Force -ErrorAction SilentlyContinue
    }
}
