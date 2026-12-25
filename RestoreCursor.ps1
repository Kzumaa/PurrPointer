Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class CursorRestorer {
    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool SystemParametersInfo(uint uiAction, uint uiParam, IntPtr pvParam, uint fWinIni);
}
"@
[CursorRestorer]::SystemParametersInfo(0x0057, 0, [IntPtr]::Zero, 0) | Out-Null
Write-Host "Default Windows cursors restored!"
