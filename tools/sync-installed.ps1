param([switch]$NoRelaunch, [switch]$SkipInstaller)

$ErrorActionPreference = 'Stop'

if (-not ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
        [Security.Principal.WindowsBuiltInRole]::Administrator)) {
    $argsElevated = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$PSCommandPath`"")
    if ($NoRelaunch) { $argsElevated += '-NoRelaunch' }
    if ($SkipInstaller) { $argsElevated += '-SkipInstaller' }
    Start-Process -FilePath 'powershell.exe' -Verb RunAs -ArgumentList $argsElevated | Out-Null
    exit
}

$root = Split-Path -Parent $PSScriptRoot
Set-Location $root
$stamp = Get-Date -Format 'yyyyMMdd_HHmmss'
$reportPath = Join-Path $root "recovery\sync-report_$stamp.txt"
$lines = [System.Collections.Generic.List[string]]::new()
function Log([string]$text) {
    $line = "[$(Get-Date -Format 'HH:mm:ss')] $text"
    $lines.Add($line)
    Write-Host $line
}

$csproj = Join-Path $root 'src\XDLauncher\XDLauncher.csproj'
$version = [regex]::Match((Get-Content $csproj -Raw), '<Version>([^<]+)</Version>').Groups[1].Value
if ([string]::IsNullOrWhiteSpace($version)) { throw 'No se pudo leer <Version> del csproj.' }
$dist = Join-Path $root 'dist\MinecraftLauncher'
$setup = Join-Path $root 'dist\MinecraftLauncher_Setup.exe'
$installDir = 'C:\Program Files\Minecraft Bedrock Launcher'
if (-not (Test-Path $installDir)) { $installDir = 'C:\Program Files\XD Launcher' }

Log "Version objetivo: $version"
Log "Directorio instalado: $installDir"

$backup = Join-Path $root "recovery\installed_backup_$stamp"
New-Item -ItemType Directory -Path $backup -Force | Out-Null
foreach ($name in @('data.path.txt', 'MinecraftLauncher.exe', 'MinecraftLauncher.dll')) {
    $source = Join-Path $installDir $name
    if (Test-Path $source) { Copy-Item $source (Join-Path $backup $name) -Force }
}
Log "Respaldo previo: $backup"

Get-Process MinecraftLauncher, MinecraftBedrockLauncher -ErrorAction SilentlyContinue | Stop-Process -Force

foreach ($project in @('src\XDLauncher\obj', 'src\XDLauncher\bin', 'src\XD.Core\obj', 'src\XD.Core\bin',
                       'src\XD.Infrastructure\obj', 'src\XD.Infrastructure\bin')) {
    Remove-Item (Join-Path $root $project) -Recurse -Force -ErrorAction SilentlyContinue
}
Log 'bin/obj limpios'

dotnet build (Join-Path $root 'XDLauncher.slnx') -c Release --nologo | Out-Null
if ($LASTEXITCODE -ne 0) { throw "dotnet build fallo ($LASTEXITCODE)." }
dotnet publish $csproj -c Release -r win-x64 --self-contained true -o $dist --nologo | Out-Null
if ($LASTEXITCODE -ne 0) { throw "dotnet publish fallo ($LASTEXITCODE)." }
Log 'Publicacion Release self-contained completada'

$exe = Join-Path $dist 'MinecraftLauncher.exe'
$fileVersion = (Get-Item $exe).VersionInfo.FileVersion
if (-not $fileVersion.StartsWith($version)) {
    throw "El EXE publicado tiene version $fileVersion; se esperaba $version."
}
Log "EXE publicado: $exe · version $fileVersion"

if (-not $SkipInstaller) {
    $iscc = Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'
    if (Test-Path $iscc) {
        & $iscc /Qp (Join-Path $root 'installer\MinecraftBedrockLauncher.iss') | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "ISCC fallo ($LASTEXITCODE)." }
        $setupVersion = (Get-Item $setup).VersionInfo.FileVersion
        if (-not $setupVersion.StartsWith($version)) {
            throw "El instalador tiene version $setupVersion; se esperaba $version."
        }
        Log "Instalador: $setup · version $setupVersion · SHA256 $((Get-FileHash $setup -Algorithm SHA256).Hash)"
    }
    else {
        Log 'ISCC no disponible; instalador no regenerado (el EXE si se publico).'
    }
}

robocopy $dist $installDir /E /R:1 /W:1 /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { throw "robocopy fallo ($LASTEXITCODE)." }
Get-ChildItem $installDir -Filter 'MinecraftBedrockLauncher.*' -ErrorAction SilentlyContinue | Remove-Item -Force
Log 'Archivos sincronizados (sin /MIR: data.path.txt se conserva)'

$installedDll = Join-Path $installDir 'MinecraftLauncher.dll'
$distDll = Join-Path $dist 'MinecraftLauncher.dll'
$installedHash = (Get-FileHash $installedDll -Algorithm SHA256).Hash
$distHash = (Get-FileHash $distDll -Algorithm SHA256).Hash
if ($installedHash -ne $distHash) { throw 'El DLL instalado no coincide con el publicado.' }
Log "Verificacion SHA256 instalada: $installedHash"

$shell = New-Object -ComObject WScript.Shell
$desktopShortcut = Join-Path ([Environment]::GetFolderPath('CommonDesktopDirectory')) 'XD Launcher.lnk'
$shortcut = $shell.CreateShortcut($desktopShortcut)
$shortcut.TargetPath = (Join-Path $installDir 'MinecraftLauncher.exe')
$shortcut.WorkingDirectory = $installDir
$shortcut.IconLocation = (Join-Path $installDir 'MinecraftLauncher.exe')
$shortcut.Save()
$startGroup = Join-Path $env:PROGRAMDATA 'Microsoft\Windows\Start Menu\Programs\XD Launcher'
New-Item -ItemType Directory -Path $startGroup -Force | Out-Null
$startShortcut = Join-Path $startGroup 'XD Launcher.lnk'
$shortcut2 = $shell.CreateShortcut($startShortcut)
$shortcut2.TargetPath = (Join-Path $installDir 'MinecraftLauncher.exe')
$shortcut2.WorkingDirectory = $installDir
$shortcut2.IconLocation = (Join-Path $installDir 'MinecraftLauncher.exe')
$shortcut2.Save()
foreach ($stale in @(
    (Join-Path $startGroup 'Minecraft Bedrock Launcher.lnk'),
    (Join-Path $startGroup 'Desinstalar XD Launcher.lnk'),
    (Join-Path $startGroup 'MINECRAFT MOBILE CONNECT.lnk'))) {
    if (Test-Path $stale) {
        Copy-Item $stale (Join-Path $backup (Split-Path $stale -Leaf)) -Force
        Remove-Item $stale -Force
    }
}
Log 'Accesos directos actualizados; los obsoletos se respaldaron'

if (-not $NoRelaunch) {
    Start-Process -FilePath (Join-Path $installDir 'MinecraftLauncher.exe') -WorkingDirectory $installDir | Out-Null
    Log 'Launcher reiniciado'
}

$lines | ForEach-Object { Add-Content -Path $reportPath -Value $_ -Encoding UTF8 }
Log "Informe: $reportPath"
