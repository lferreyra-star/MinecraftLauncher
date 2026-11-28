param([string]$Exe = "C:\Users\EVIL\Documents\xD\src\XDLauncher\bin\Debug\net10.0-windows10.0.19041.0\win-x64\MinecraftLauncher.exe")

Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing

$exe = $Exe
$out = "C:\Users\EVIL\Documents\xD\captures\universe_home_final.png"

$proc = Start-Process -FilePath $exe -PassThru
Start-Sleep -Seconds 14

Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class WinApiKeys {
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
}
"@
[WinApiKeys]::ShowWindow($proc.MainWindowHandle, 3) | Out-Null
[WinApiKeys]::SetForegroundWindow($proc.MainWindowHandle) | Out-Null
Start-Sleep -Seconds 2

$targets = @("Java", "Bedrock", "Servers", "Performance", "Themes", "Backup", "Ajustes", "Mods", "Versiones", "Inicio")
foreach ($target in $targets) {
    if ($proc.HasExited) { Write-Output "$target : LAUNCHER CERRADO"; break }
    [WinApiKeys]::SetForegroundWindow($proc.MainWindowHandle) | Out-Null
    [System.Windows.Forms.SendKeys]::SendWait("^k")
    Start-Sleep -Milliseconds 600
    [System.Windows.Forms.SendKeys]::SendWait($target)
    Start-Sleep -Milliseconds 600
    [System.Windows.Forms.SendKeys]::SendWait("{ENTER}")
    Start-Sleep -Milliseconds 900
    Write-Output "$target : ENVIADO"
}

[WinApiKeys]::SetForegroundWindow($proc.MainWindowHandle) | Out-Null
Start-Sleep -Seconds 2
$bounds = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
$bitmap = New-Object System.Drawing.Bitmap($bounds.Width, $bounds.Height)
$graphics = [System.Drawing.Graphics]::FromImage($bitmap)
$graphics.CopyFromScreen($bounds.Location, [System.Drawing.Point]::Empty, $bounds.Size)
$bitmap.Save($out, [System.Drawing.Imaging.ImageFormat]::Png)
$graphics.Dispose()
$bitmap.Dispose()

Write-Output ("Proceso activo: " + (-not $proc.HasExited))
if (-not $proc.HasExited) { $proc.Kill() }
Write-Output $out
