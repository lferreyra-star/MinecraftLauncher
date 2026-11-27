# XD Launcher — Plan de evolución y registro de cambios

## Estado verificado

- SDK instalado: .NET 11.0.100. Destino: `net10.0-windows10.0.19041.0`, WPF, x64.
- Proyectos: `src/XDLauncher/XDLauncher.csproj` (aplicación) y `tools/AssetGen/AssetGen.csproj` (herramienta de assets). Sin solución `.sln`, sin paquetes NuGet: solo BCL de .NET.
- Compilación de referencia: `dotnet build src/XDLauncher/XDLauncher.csproj -c Debug -p:Platform=x64` → 0 errores; 6 advertencias preexistentes (`OnboardingWindow.Language` y `MainWindow.xaml.cs:79-80`).
- Pruebas de referencia: `MinecraftLauncher.exe --selftest` → 20 comprobaciones, resultado correcto (dependen de red las pruebas [13]–[16] y [19]).
- Versión actual: 1.3.9 (`XDLauncher.csproj:19`).

## Inventario de funcionalidades

### FUNCIONANDO
- Java: manifiesto oficial Mojang, instalación de versiones con verificación SHA-1, librerías/natives, Fabric, Forge, NeoForge y Quilt (instaladores/perfiles oficiales ejecutados, versión derivada y argumentos heredados), lanzamiento real, workspaces Premium/No-Premium aislados, perfiles persistentes, gestor de resource packs/shaders/datapacks/mundos con backups y restauración.
- Mods: cliente Modrinth real, búsqueda paginada, instalación con hash, dependencias obligatorias, activar/desactivar, actualización, biblioteca por perfil, modpacks `.mrpack`.
- Bedrock: detección mediante PackageManager, verificación de componentes, lanzamiento COM con respaldo de shell, importación, eliminación, activación y desactivación de complementos, inventario de mundos con copias ZIP y restauración.
- Mobile Connect: enumeración ADB, conexión/pairing Wi-Fi, captura de pantalla, scrcpy real, inyección táctil con foco real, reconexión automática, transferencia de archivos por `adb push/pull`, inicialización y cierre conectados al ciclo de vida.
- Descargas: reanudación por rangos HTTP, pausa y reanudación desde la UI, velocidad y ETA reales, reintentos con retroceso, descarga atómica, errores tipificados.
- Actualizaciones: comprobación GitHub, extracción del SHA-256, descarga verificada e instalador silencioso.
- Autenticación: cuenta XD (Firebase), flujo Google con puente loopback y nonce, DPAPI, handoff `xdlauncher://`.
- Interfaz: 10 temas, acentos, fondos, animaciones, navegación, toasts globales, persistencia atómica de ajustes.
- Diagnóstico: LogService con rotación y redacción de credenciales, manejadores globales de excepciones, `--selftest`.

### INCOMPLETO
- Gestión de perfiles Java: todos los campos principales editables (memoria, Java, directorio, loader y argumentos JVM), duplicado de perfiles y persistencia aislada verificada.
- Perfiles Java: falta duplicar perfiles, argumentos JVM por perfil y selector de workspace enlazado.
- Bedrock: la comprobación de versión es heurística (los complementos ya pueden activarse y desactivarse).
- Mobile: calibración con letterbox imprecisa e instalación de APK no implementada.
- Descargas: sin cola concurrente limitada; la verificación SHA-256 sigue limitada a updates y scrcpy.
- Actualizaciones: sin ajustes de UI, reintento ni recuperación/rollback.
- Autenticación: la pila Microsoft no es alcanzable desde la UI; la renovación programada de token sigue pendiente (los tokens ya no se escriben en logs).
- Pruebas: `--selftest` son pruebas de integración con servicios reales; no hay proyecto de pruebas unitarias.

### NO IMPLEMENTADO
- CurseForge e instalación APK en móvil.
- Compra/instalación desde Microsoft Store (los botones abren la URI de la Store).
- XD Profile, XD Modpacks, XD Servers, XD Performance, XD Themes como módulos propios.
- Métricas de rendimiento y rollback de actualizaciones.

## Plan por fases

1. **Fase 1 — Estabilidad y arquitectura**: `App.xaml.cs`, `LogService.cs`, `DiagnosticService.cs`, `ShellViewModel.cs`, `Core/Commands.cs`, `HomeViewModel.cs`, `SelfTestService.cs`.
2. **Fase 2 — Java Edition**: `JavaService.cs`, `JavaViewModel.cs`, `JavaWorkspace.cs`, `JavaView.xaml`, `ModsCenterViewModel.cs`, nuevo servicio de loaders oficiales.
3. **Fase 3 — Bedrock**: `GameService.cs`, `AddonService.cs`, `AddonsViewModel.cs`, `GameView.xaml`.
4. **Fase 4 — Mobile Connect**: `MobileConnectState.cs`, `AdbService.cs`, `InputMappingService.cs`, `MobileView.xaml`.
5. **Fase 5 — Módulos XD**: nuevos ViewModels/Views y navegación en `ShellViewModel.cs` / `App.xaml`.
6. **Fase 6 — Descargas y actualizaciones**: `DownloadService.cs`, `DownloadViewModel.cs`, `UpdateService.cs`, `UpdateCheckService.cs`.
7. **Fase 7 — Autenticación y seguridad**: `AuthService.cs`, `XdAuthService.cs`, `LocalAuthBridge.cs`, `App.xaml.cs`.
8. **Fase 8 — XD Universe**: `Themes/*.xaml`, `MainWindow.xaml`, `Core/AnimationHelper.cs`.
9. **Fase 9 — Calidad**: proyecto de pruebas unitarias, escenarios de fallo reales.

Cada entrega: analizar → listar archivos → implementar → compilar → ejecutar `--selftest` → verificar regresiones → documentar.

## Registro de cambios

### Fase 7, entrega 1 — Credenciales fuera de los registros
- `Services/LogService.cs`: redacción de JWT, tokens Bearer y parámetros `access_token`, `id_token`, `refresh_token`, `auth_session` antes de escribir cada línea.
- `Services/SelfTestService.cs`: prueba [30] determinista de redacción.
- Verificación: build 0 errores; `--selftest` correcto con 30 comprobaciones.

### Fase 6, entrega 1 — Pausa, reanudación y ETA
- `Models/Models.cs` (`DownloadItem`): cálculo real de velocidad y ETA, `MarkPaused`, botones `CanPause`/`CanResume` y limpieza en `Reset`.
- `Services/MinecraftDownloadService.cs`: pausa mediante cancelación controlada, reanudación desde el archivo `.part` y distinción entre cancelar y pausar.
- `ViewModels/DownloadViewModel.cs` + `Views/DownloadView.xaml`: comandos Pausar/Reanudar y visualización de velocidad y tiempo estimado.
- `Services/SelfTestService.cs`: prueba [29] de velocidad, ETA, pausa y reinicio.
- Verificación: build 0 errores; `--selftest` correcto con 29 comprobaciones.

### Fase 4, entrega 2 — Transferencia de archivos
- `Services/AdbService.cs`: `PushAsync` y `PullAsync` reales con `adb push/pull`, tiempo de espera y citado seguro de rutas.
- `Services/DialogService.cs`: selector genérico de archivos.
- `ViewModels/MobileConnectState.cs` + `Views/MobileView.xaml`: comandos y botones "ENVIAR ARCHIVO" / "RECIBIR ARCHIVO" con destino y carpeta elegidos por el usuario.
- `Services/SelfTestService.cs`: prueba [28] de citado de rutas con espacios y comillas.
- Verificación: build 0 errores; `--selftest` correcto con 28 comprobaciones. La transferencia real requiere un dispositivo conectado, por lo que no se declara probada en este entorno.

### Fase 4, entrega 1 — Control táctil y reconexión
- `ViewModels/MobileConnectState.cs`: el puente de entrada recibe el handle de la ventana del launcher y de scrcpy, de modo que `HasFocus` ya permite mapear teclas y ratón solo cuando el foco está en la transmisión; se comprueba el resultado de `ConfigureAsync`.
- `ViewModels/MobileConnectState.cs`: `AutoReconnect` ahora reinicia la transmisión al perder el teléfono en lugar de solo notificar.
- Verificación: build 0 errores; `--selftest` correcto con 27 comprobaciones (sin regresiones).

### Fase 3, entrega 2 — Activación de complementos
- `Services/AddonService.cs`: `SetEnabled` mueve packs entre la carpeta oficial de Minecraft y `library/disabled`, sin borrarlos; rechaza reactivar `.mcaddon` mediante movimiento simple.
- `ViewModels/AddonsViewModel.cs` + `Views/AddonsView.xaml`: comando y botón "Activar/Desactivar" por complemento con recarga posterior.
- `Services/SelfTestService.cs`: prueba [27] real de desactivación y reactivación en directorios temporales.
- Verificación: build 0 errores; `--selftest` correcto con 27 comprobaciones.

### Fase 3, entrega 1 — Mundos Bedrock
- `Services/Paths.cs`: directorio global `backups` para copias Bedrock.
- `Services/BedrockWorldService.cs`: inventario de mundos desde `com.mojang/minecraftWorlds`, backup ZIP y restauración con validación de rutas; no toca archivos protegidos del paquete.
- `ViewModels/GameState.cs` + `Views/GameView.xaml(.cs)`: sección de mundos con actualización, respaldo, restauración y apertura de carpeta; carga diferida al abrir la vista.
- `Services/SelfTestService.cs`: prueba [26] con mundo, copia y restauración en directorio temporal.
- Verificación: build 0 errores; `--selftest` correcto con 26 comprobaciones.

### Fase 2, entrega 4 — Recursos Java
- `Services/JavaWorkspace.cs`: directorio `backups` por workspace.
- `Services/JavaResourceService.cs`: inventario real de resource packs, shaders, datapacks y mundos; backup ZIP de mundos; restauración con validación de rutas; importación de packs desde ZIP.
- `Services/DialogService.cs`: selector de archivos ZIP.
- `ViewModels/JavaResourcesViewModel.cs`, `Views/JavaResourcesView.xaml(.cs)`: gestor de recursos con filtro, importación, backup, restauración y apertura de carpeta; carga diferida al abrir la vista.
- `App.xaml` + `ShellViewModel.cs`: nueva sección "Recursos Java" en navegación y accesos rápidos.
- `Services/SelfTestService.cs`: prueba [25] real con pack, mundo, datapack, copia y restauración en workspace temporal.
- Verificación: build 0 errores; `--selftest` correcto con 25 comprobaciones.

### Fase 2, entrega 3 — Perfiles JVM
- `Services/JavaWorkspace.cs`: `JvmArguments` en `JavaProfile`, persistido con el resto del perfil.
- `Services/JavaService.cs`: `LaunchAsync` acepta argumentos JVM extra y `ParseJvmArguments` los tokeniza respetando comillas; se pasan mediante `ArgumentList` (sin shell).
- `ViewModels/JavaViewModel.cs`: propiedad `JvmArguments`, comando `DuplicateProfileCommand` (copia de configuración a otra versión del manifiesto) y notificación de estado.
- `Views/JavaView.xaml`: campo de argumentos JVM, botón "DUPLICAR PERFIL" y etiqueta de loader "POR PERFIL".
- `Services/SelfTestService.cs`: pruebas [23] (tokenización con comillas) y [24] (persistencia en workspace aislado).
- Verificación: build 0 errores; `--selftest` correcto con 24 comprobaciones.

### Fase 2, entrega 2 — NeoForge y Quilt reales
- `Services/LoaderInstallerService.cs`: resolvedores oficiales de NeoForge (Maven metadata + versión recomendada por MC) y Quilt (meta API + perfil).
- `Services/JavaService.cs`: `NeoForgeVersionId` (id oficial `neoforge-<versión>`), `QuiltVersionId`, `InstallNeoForgeAsync`, `InstallQuiltAsync` y helper compartido `InstallFromOfficialInstallerAsync` con SHA-1 y `launcher_profiles.json`.
- `ViewModels/JavaViewModel.cs`: manejo genérico de los cuatro loaders (estado, comando "Instalar cargador", preparación antes de jugar y `GetLaunchVersionId`).
- `Services/SelfTestService.cs` + `App.xaml.cs`: prueba [22] y flag `--loaders-test`.
- Verificación: build 0 errores; `--selftest` correcto; `--loaders-test` → NeoForge 20.4.253 y Quilt 0.20.0-beta.9 instalados e identificados como `neoforge-20.4.253` y `1.20.4-quilt`.

### Fase 2, entrega 1 — Forge real
- `Services/LoaderInstallerService.cs`: resolvedor de Forge reutilizable.
- `Services/JavaService.cs`: `ForgeVersionId`, `InstallForgeAsync` (SHA-1 del maven, ejecución del instalador oficial con Java, `launcher_profiles.json`, fusión de librerías/argumentos/logging del padre) e `InstallAsync` ya verifica hashes publicados.
- `ViewModels/JavaViewModel.cs`: Forge en `ModLoaderOptions`, estado de versión derivada, comando único "Instalar cargador", instalación automática al instalar la versión y preparación antes de jugar; se eliminó el retroceso silencioso a Vanilla.
- `Views/JavaView.xaml`: botón "INSTALAR CARGADOR".
- `Services/SelfTestService.cs` + `App.xaml.cs`: prueba [21] determinista y flag `--forge-test` con instalación aislada de Forge 1.16.5.
- Verificación: build 0 errores; `--selftest` correcto; `--forge-test` → `Forge 36.2.34 instalado como 1.16.5-forge-36.2.34 · bibliotecas 67 · argumentos heredados`.

### Fase 1, entrega 1 — base estable
- `Core/Commands.cs`: `NavigationItem` inicializa sus propiedades no anulables, eliminando advertencias CS8618.
- `ViewModels/HomeViewModel.cs`: selección de banner robusta ante parámetro nulo.
- `ViewModels/ShellViewModel.cs`: flujo de actualización `async`/`await` de extremo a extremo; la confirmación se marshala al dispatcher sin recursión ni fire-and-forget.
- `Services/SelfTestService.cs`: nueva prueba [20] determinista (normalización de loaders, saneamiento PII del diagnóstico, catálogo de instaladores).
- Verificación: compilación con 0 errores (6 advertencias preexistentes); `--selftest` correcto, incluida la prueba [20].

### Entregas previas de estabilización (auditoría)
- Lanzamiento Bedrock deja de informar éxito falso; regex del SHA-256 del release corregido.
- Complementos y descargas cargan automáticamente; toasts sincronizados con el dispatcher.
- Actualización de mods aislada por perfil; búsqueda Modrinth cancelable y caché concurrente.
- Mobile Connect inicializado y disposed con el ciclo de la shell; scrcpy no cierra procesos ajenos.
- Verificación SHA-1 de Mojang en librerías, cliente e índice de recursos.
- Botón ficticio "Descargar mods" sustituido por navegación al Centro de Mods; eliminado `ModDownloadService.cs` (URLs no oficiales).
- Informe de selftest con PII excluido del instalador y borrado de `dist/`.
- Bindings rotos, toggle invertido, acento personalizado en vivo, toggle de inicio con Windows, versiones dinámicas y nombres accesibles.

## Pendiente para las próximas entregas

NeoForge y Quilt reales, duplicado de perfiles y argumentos JVM, mundo/backups Bedrock, foco táctil y transferencia de archivos, gestor de descargas con pausa/ETA, rollback de updates, renovación de tokens, módulos XD, proyecto de pruebas unitarias y revisión de contraste/reduced-motion.

## Comandos de verificación

```bat
dotnet build src/XDLauncher/XDLauncher.csproj -c Debug -p:Platform=x64
MinecraftLauncher.exe --selftest
MinecraftLauncher.exe --forge-test
MinecraftLauncher.exe --loaders-test
```
