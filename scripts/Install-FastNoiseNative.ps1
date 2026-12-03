[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidateNotNullOrEmpty()]
    [string]$DestinationPath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$releaseUrl = 'https://github.com/Auburn/FastNoise2/releases/download/v1.1.1/FastNoise2-v1.1.1-Win64-MSVC.zip'
$expectedArchiveHash = 'E6513CA17AAABC1F78DC32C0EAF7628C7B55B303145127808F7C51D9088C53D9'
$expectedDllHash = 'C78A2D6BF0BC774E97B6ECEEC8BC299B1F67F3372D21756EBD766E9A40796F1D'
$temporaryDirectory = Join-Path ([System.IO.Path]::GetTempPath()) "InfiniteCanvasWPF-FastNoise2-$([Guid]::NewGuid().ToString('N'))"

try {
    $resolvedDestination = [System.IO.Path]::GetFullPath($DestinationPath)
    if (Test-Path -LiteralPath $resolvedDestination -PathType Leaf) {
        $existingHash = (Get-FileHash -LiteralPath $resolvedDestination -Algorithm SHA256).Hash
        if ($existingHash -eq $expectedDllHash) {
            Write-Output "FastNoise.dll already matches the pinned v1.1.1 release."
            return
        }

        throw "Refusing to overwrite an existing FastNoise.dll with an unexpected hash at '$resolvedDestination'."
    }

    $archivePath = Join-Path $temporaryDirectory 'FastNoise2-v1.1.1-Win64-MSVC.zip'
    $extractDirectory = Join-Path $temporaryDirectory 'extracted'
    New-Item -ItemType Directory -Path $extractDirectory -Force | Out-Null

    Invoke-WebRequest -Uri $releaseUrl -OutFile $archivePath
    $archiveHash = (Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash
    if ($archiveHash -ne $expectedArchiveHash) {
        throw "FastNoise2 release archive SHA-256 mismatch. Expected $expectedArchiveHash, received $archiveHash."
    }

    Expand-Archive -LiteralPath $archivePath -DestinationPath $extractDirectory
    $sourceDll = Join-Path $extractDirectory 'FastNoise2\bin\FastNoise.dll'
    if (-not (Test-Path -LiteralPath $sourceDll -PathType Leaf)) {
        throw "FastNoise.dll is missing from the verified FastNoise2 release archive."
    }

    $sourceHash = (Get-FileHash -LiteralPath $sourceDll -Algorithm SHA256).Hash
    if ($sourceHash -ne $expectedDllHash) {
        throw "FastNoise.dll SHA-256 mismatch. Expected $expectedDllHash, received $sourceHash."
    }

    $destinationDirectory = Split-Path -Parent $resolvedDestination
    New-Item -ItemType Directory -Path $destinationDirectory -Force | Out-Null
    $temporaryDestination = "$resolvedDestination.$PID.tmp"
    try {
        Copy-Item -LiteralPath $sourceDll -Destination $temporaryDestination
        $copiedHash = (Get-FileHash -LiteralPath $temporaryDestination -Algorithm SHA256).Hash
        if ($copiedHash -ne $expectedDllHash) {
            throw "Copied FastNoise.dll SHA-256 mismatch. Expected $expectedDllHash, received $copiedHash."
        }

        Move-Item -LiteralPath $temporaryDestination -Destination $resolvedDestination
    }
    finally {
        if (Test-Path -LiteralPath $temporaryDestination) {
            Remove-Item -LiteralPath $temporaryDestination -Force
        }
    }

    Write-Output "Installed the verified FastNoise2 v1.1.1 native library at '$resolvedDestination'."
}
finally {
    if (Test-Path -LiteralPath $temporaryDirectory) {
        Remove-Item -LiteralPath $temporaryDirectory -Recurse -Force
    }
}
