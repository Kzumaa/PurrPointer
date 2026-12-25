$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$exePath = Join-Path $root "PurrPointer.exe"
$icoPath = Join-Path $root "PurrPointer.ico"

if (-not (Test-Path $exePath)) {
    throw "PurrPointer.exe not found. Run build.ps1 first."
}

$wsh = New-Object -ComObject WScript.Shell

function New-Shortcut([string]$lnkPath, [string]$target, [string]$arguments, [string]$description, [string]$iconLocation) {
    $dir = Split-Path -Parent $lnkPath
    if (-not (Test-Path $dir)) { New-Item -ItemType Directory -Path $dir -Force | Out-Null }
    $sc = $wsh.CreateShortcut($lnkPath)
    $sc.TargetPath = $target
    if ($arguments) { $sc.Arguments = $arguments }
    $sc.WorkingDirectory = $root
    $sc.Description = $description
    if ($iconLocation) { $sc.IconLocation = $iconLocation }
    $sc.Save()
    Write-Host "Created shortcut: $lnkPath"
}

$iconSpec = if (Test-Path $icoPath) { "$icoPath,0" } else { "$exePath,0" }

# 1. Desktop Launcher
$desktopLnk = Join-Path ([Environment]::GetFolderPath("Desktop")) "PurrPointer.lnk"
New-Shortcut $desktopLnk $exePath "" "Launch PurrPointer Desktop Cat Cursor" $iconSpec

# 2. Start Menu Launcher (searchable via Windows key -> 'PurrPointer')
$startMenuDir = Join-Path ([Environment]::GetFolderPath("Programs")) "PurrPointer"
New-Shortcut (Join-Path $startMenuDir "PurrPointer.lnk") $exePath "" "Launch PurrPointer Desktop Cat Cursor" $iconSpec
New-Shortcut (Join-Path $startMenuDir "PurrPointer (Tray Only).lnk") $exePath "--minimized" "Start PurrPointer silently in the system tray" $iconSpec
New-Shortcut (Join-Path $startMenuDir "Restore Default Windows Cursor.lnk") $exePath "--restore-cursor" "Restore standard Windows mouse cursor immediately" "shell32.dll,238"

Write-Host "All PurrPointer launchers installed!"
