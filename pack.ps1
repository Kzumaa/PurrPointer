param(
    [string]$Version = "v1.0.0"
)

$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$exePath = Join-Path $root "PurrPointer.exe"

if (-not (Test-Path $exePath)) {
    Write-Host "PurrPointer.exe not found, building first..."
    powershell -ExecutionPolicy Bypass -File (Join-Path $root "build.ps1")
}

$distDir = Join-Path $root "dist"
$stageDir = Join-Path $distDir "PurrPointer"
$zipName = "PurrPointer-$Version-Windows.zip"
$zipPath = Join-Path $distDir $zipName

if (Test-Path $stageDir) { Remove-Item $stageDir -Recurse -Force }
if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
New-Item -ItemType Directory -Path $stageDir -Force | Out-Null

$filesToPack = @(
    "PurrPointer.exe",
    "PurrPointer.ico",
    "InstallLauncher.ps1",
    "RestoreCursor.ps1",
    "QuickStart.txt",
    "LICENSE"
)

foreach ($f in $filesToPack) {
    $src = Join-Path $root $f
    if (Test-Path $src) {
        Copy-Item $src -Destination $stageDir
    }
}

Compress-Archive -Path (Join-Path $stageDir "*") -DestinationPath $zipPath -CompressionLevel Optimal
Remove-Item $stageDir -Recurse -Force

$sizeKb = [Math]::Round((Get-Item $zipPath).Length / 1KB, 1)
Write-Host "Packed release archive: $zipPath ($sizeKb KB)"
