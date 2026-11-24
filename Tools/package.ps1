# Builds the downloads of a release for one system:
#
#   Tools\package.ps1 [-Runtime win-x64] [-Output <folder>]
#
# Runtime: win-x64 (default), win-arm64, linux-x64, linux-arm64, linux-musl-x64, osx-x64, osx-arm64.
# Output:  default artifacts\release in the repository (ignored by git).
#
# What the output folder holds when it is done:
#   CommitFence-<runtime>.zip         the app (commitfenceapp), self-contained, with the command line beside it
#                                     (commitfence and its analyzers folder), LICENSE, THIRD-PARTY-NOTICES.md and a licenses folder
#   commitfence-cli-<runtime>.zip     the command line alone, with its analyzers folder, LICENSE, THIRD-PARTY-NOTICES.md and a
#                                     licenses folder
# The licenses folders are made by Tools\collect_licenses.py from the files the NuGet packages carry themselves.
#   SHA256SUMS.txt                    the SHA-256 of each zip, in the form `sha256sum` prints
#
# The command line is built by Tools\publish.ps1, the same one-file program that Tools\check-all.sh checks.
param(
    [string]$Runtime = 'win-x64',
    [string]$Output = ''
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem

$repository = Split-Path -Parent $PSScriptRoot
if ($Output -eq '') {
    $Output = Join-Path $repository 'artifacts\release'
}

$Output = [System.IO.Path]::GetFullPath($Output)
$program = if ($Runtime.StartsWith('win-')) { '.exe' } else { '' }

$staging = Join-Path $Output 'staging'
$cliFolder = Join-Path $staging "commitfence-cli-$Runtime"
$appFolder = Join-Path $staging "CommitFence-$Runtime"

if (Test-Path $staging) {
    Remove-Item -Recurse -Force $staging
}

New-Item -ItemType Directory -Force -Path $Output | Out-Null

# the command line
& (Join-Path $PSScriptRoot 'publish.ps1') -Runtime $Runtime -Output $cliFolder | Out-Host

# the app
$appArguments = @(
    'publish', (Join-Path $repository 'App\CF.App\CF.App.csproj'),
    '-c', 'Release',
    '-r', $Runtime,
    '--self-contained', 'true',
    '-o', $appFolder,
    '-p:PublishSingleFile=true',
    '-p:IncludeNativeLibrariesForSelfExtract=true',
    '-p:EnableCompressionInSingleFile=true',
    '-p:SatelliteResourceLanguages=en',
    '-p:PublishDocumentationFile=false',
    '-p:DebugType=none',
    '-p:DebugSymbols=false'
)

& dotnet @appArguments | Out-Host
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish of the app failed with exit code $LASTEXITCODE"
}

# symbol and documentation files of the packages are not part of a download
Get-ChildItem -Path $appFolder -File | Where-Object { $_.Extension -in '.pdb', '.xml' } | Remove-Item -Force

# the app always has the command line beside it, from the same build
Copy-Item (Join-Path $cliFolder "commitfence$program") $appFolder
Copy-Item (Join-Path $cliFolder 'analyzers') $appFolder -Recurse -Force

# the license and notice files the shipped packages carry themselves, in a licenses folder of each download
$python = if (Get-Command ai-py -ErrorAction SilentlyContinue) { 'ai-py' } elseif (Get-Command python3 -ErrorAction SilentlyContinue) { 'python3' } else { 'python' }
$collector = Join-Path $PSScriptRoot 'collect_licenses.py'
$cliAssets = Join-Path $repository 'App\CF.Cli\obj\project.assets.json'
$appAssets = Join-Path $repository 'App\CF.App\obj\project.assets.json'
& $python $collector (Join-Path $cliFolder 'licenses') $cliAssets | Out-Host
if ($LASTEXITCODE -ne 0) {
    throw 'collecting the licenses of the command line failed'
}

& $python $collector (Join-Path $appFolder 'licenses') $appAssets $cliAssets | Out-Host
if ($LASTEXITCODE -ne 0) {
    throw 'collecting the licenses of the app failed'
}

foreach ($folder in @($cliFolder, $appFolder)) {
    Copy-Item (Join-Path $repository 'LICENSE') $folder
    Copy-Item (Join-Path $repository 'THIRD-PARTY-NOTICES.md') $folder
}

# the zips and their sums
$zips = @("CommitFence-$Runtime.zip", "commitfence-cli-$Runtime.zip")
$sums = @()
foreach ($zip in $zips) {
    $source = Join-Path $staging ([System.IO.Path]::GetFileNameWithoutExtension($zip))
    $target = Join-Path $Output $zip
    if (Test-Path $target) {
        Remove-Item -Force $target
    }

    # entry names use '/', so that the zip unpacks the same everywhere
    $archive = [System.IO.Compression.ZipFile]::Open($target, 'Create')
    try {
        Get-ChildItem -Path $source -Recurse -File | Sort-Object FullName | ForEach-Object {
            $entry = $_.FullName.Substring($source.Length + 1).Replace('\', '/')
            [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $_.FullName, $entry, 'Optimal') | Out-Null
        }
    }
    finally {
        $archive.Dispose()
    }

    $hash = (Get-FileHash -Algorithm SHA256 -Path $target).Hash.ToLowerInvariant()
    $sums += "$hash  $zip"
}

[System.IO.File]::WriteAllText((Join-Path $Output 'SHA256SUMS.txt'), (($sums -join "`n") + "`n"), (New-Object System.Text.UTF8Encoding($false)))
Remove-Item -Recurse -Force $staging

Get-ChildItem -Path $Output -File |
    Sort-Object Name |
    ForEach-Object { '{0,12:N0}  {1}' -f $_.Length, $_.Name }
