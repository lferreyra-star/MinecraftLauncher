param([int]$Width = 1920, [int]$Height = 1080)

Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing

$exe = "C:\Users\EVIL\Documents\xD\src\XDLauncher\bin\Debug\net10.0-windows10.0.19041.0\win-x64\MinecraftLauncher.exe"
$out = "C:\Users\EVIL\Documents\xD\captures\universe_home_${Width}x${Height}.png"

$proc = Start-Process -FilePath $exe -PassThru
Start-Sleep -Seconds 12

Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class WinApi {
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr hWnd, int x, int y, int w, int h, bool repaint);
}
"@
if ($proc.HasExited) { throw "El launcher se cerró antes de la captura." }
if ($Width -ge 1900 -and $Height -ge 1000) {
    [WinApi]::ShowWindow($proc.MainWindowHandle, 3) | Out-Null
} else {
    [WinApi]::ShowWindow($proc.MainWindowHandle, 9) | Out-Null
    [WinApi]::MoveWindow($proc.MainWindowHandle, 0, 0, $Width, $Height, $true) | Out-Null
}
[WinApi]::SetForegroundWindow($proc.MainWindowHandle) | Out-Null
Start-Sleep -Seconds 2

$bounds = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
$bitmap = New-Object System.Drawing.Bitmap($bounds.Width, $bounds.Height)
$graphics = [System.Drawing.Graphics]::FromImage($bitmap)
$graphics.CopyFromScreen($bounds.Location, [System.Drawing.Point]::Empty, $bounds.Size)
$bitmap.Save($out, [System.Drawing.Imaging.ImageFormat]::Png)
$graphics.Dispose()
$bitmap.Dispose()

Write-Output ("Proceso activo: " + (-not $proc.HasExited))
if (-not $proc.HasExited) {
    $proc.Kill()
}
Write-Output $out
