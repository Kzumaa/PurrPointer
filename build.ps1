$ErrorActionPreference = "Stop"

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "Could not find .NET Framework C# compiler at $csc"
}

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$outExe = Join-Path $root "PurrPointer.exe"
$iconFile = Join-Path $root "PurrPointer.ico"
$soundsDir = Join-Path $root "sounds"
$sources = Get-ChildItem (Join-Path $root "src") -Filter "*.cs" | ForEach-Object { $_.FullName }

function Invoke-Compile([string]$win32IconPath) {
    $argsList = @(
        "/nologo",
        "/target:winexe",
        "/optimize+",
        "/platform:anycpu",
        "/out:$outExe",
        "/reference:System.dll",
        "/reference:System.Core.dll",
        "/reference:System.Drawing.dll",
        "/reference:System.Windows.Forms.dll"
    )
    if ($win32IconPath -and (Test-Path $win32IconPath)) {
        $argsList += "/win32icon:$win32IconPath"
    }
    if (Test-Path $soundsDir) {
        Get-ChildItem $soundsDir -Filter "*.wav" | ForEach-Object {
            $argsList += ("/resource:" + $_.FullName + "," + $_.Name)
        }
    }
    $argsList += $sources

    & $csc @argsList
    if ($LASTEXITCODE -ne 0) {
        throw "Compilation failed with exit code $LASTEXITCODE"
    }
}

Write-Host "Building PurrPointer.exe..."
if (-not (Test-Path $iconFile)) {
    Invoke-Compile $null
    $p = Start-Process -FilePath $outExe -ArgumentList "--generate-icon", $iconFile -Wait -PassThru
    if ($p.ExitCode -ne 0 -or -not (Test-Path $iconFile)) {
        throw "Failed to generate PurrPointer.ico"
    }
}

Invoke-Compile $iconFile
Write-Host "Build succeeded with embedded icon & sounds: $outExe"
