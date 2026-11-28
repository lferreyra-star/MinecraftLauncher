param([string]$Exe = "C:\Users\EVIL\Documents\xD\src\XDLauncher\bin\Debug\net10.0-windows10.0.19041.0\win-x64\MinecraftLauncher.exe")

Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing

$exe = $Exe
$out = "C:\Users\EVIL\Documents\xD\captures\home_return_probe.png"

$proc = Start-Process -FilePath $exe -PassThru
Start-Sleep -Seconds 14

Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class WinProbe {
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
}
"@
[WinProbe]::ShowWindow($proc.MainWindowHandle, 3) | Out-Null
[WinProbe]::SetForegroundWindow($proc.MainWindowHandle) | Out-Null
Start-Sleep -Seconds 2

function Go([string]$query) {
    [WinProbe]::SetForegroundWindow($proc.MainWindowHandle) | Out-Null
    [System.Windows.Forms.SendKeys]::SendWait("^k")
    Start-Sleep -Milliseconds 700
    [System.Windows.Forms.SendKeys]::SendWait($query)
    Start-Sleep -Milliseconds 700
    [System.Windows.Forms.SendKeys]::SendWait("{ENTER}")
    Start-Sleep -Seconds 3
}

Go "java"
Go "inicio"
[WinProbe]::SetForegroundWindow($proc.MainWindowHandle) | Out-Null
Start-Sleep -Seconds 2
$bounds = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
$bitmap = New-Object System.Drawing.Bitmap($bounds.Width, $bounds.Height)
$graphics = [System.Drawing.Graphics]::FromImage($bitmap)
$graphics.CopyFromScreen($bounds.Location, [System.Drawing.Point]::Empty, $bounds.Size)
$bitmap.Save($out, [System.Drawing.Imaging.ImageFormat]::Png)
$graphics.Dispose()
$bitmap.Dispose()
$proc.Kill()
Write-Output $out
