# XD Launcher — Plan de evolución y registro de cambios

## Estado verificado

- SDK en uso: .NET 10.0.15. Destino: `net10.0-windows10.0.19041.0`, WPF, x64.
- Solución: `XDLauncher.slnx` con `src/XD.Core`, `src/XD.Infrastructure`, `src/XDLauncher` y `tests/XD.Tests`. Sin paquetes NuGet: solo BCL de .NET.
- Compilación de referencia: `dotnet build XDLauncher.slnx -c Debug --nologo` → 0 errores, 0 advertencias.
- Pruebas de referencia: `dotnet run --project tests/XD.Tests/XD.Tests.csproj -c Debug --no-build` → 10/10; `MinecraftLauncher.exe --selftest` → 31/31, resultado correcto (algunas pruebas dependen de red).
- Versión actual: 2.0.0.0 (`src/XDLauncher/XDLauncher.csproj`); “2.1” es la revisión visual correctora, sin cambio de versión de producto.

## XD Launcher 2.0.0 — HYPER MEGA UPDATE

### ENTREGA 1 — Auditoría, arquitectura y estabilidad (completada)

- `AUDITORIA_XD_1.x_PLAN_2.0.0.md`: auditoría completa, clasificación conservar/mejorar/sustituir y plan de migración 1.x → 2.0.0.
- `XDLauncher.slnx`: solución única con `src/XD.Core`, `src/XD.Infrastructure`, `src/XDLauncher` y `tests/XD.Tests`. Sin paquetes NuGet.
- `XD.Core`: `Result<T>`/`AppError` con códigos, `IServiceContainer`, `IAppLogger`, `ISecureStore`, `IClock`, `IOperationContext`, `SecretRedactor` y contratos de migración (`SchemaVersion=4`).
- `XD.Infrastructure`: `ServiceContainer` con singleton/transient, inyección por constructor y detección de ciclos; `JsonlLogger` con redacción; `DpapiSecureStore`; `JsonFileStore` atómico; `OperationContext`; `MigrationService` con ZIP previo, preservación de campos desconocidos, `.v3.bak` e informe.
- Integración: `App.xaml.cs` compone servicios al arrancar, ejecuta la migración antes de leer ajustes, ofrece `--migrate`, registra logs estructurados y libera el contenedor al salir. `AccountStore` delegó DPAPI al servicio compartido; `LogService.Scrub` delega en `SecretRedactor`.
- Corrección de las 6 advertencias preexistentes: `OnboardingWindow.SelectedLanguage` y comprobaciones nulas en `MainWindow.ApplyAmbientVisuals`.
- Punto de recuperación: `recovery/XD_1.3.9_baseline.tar.gz` y tag `xd-1.3.9-baseline`.
- Verificación: `dotnet build XDLauncher.slnx -c Debug` → 0 errores, 0 advertencias; `dotnet run --project tests/XD.Tests/XD.Tests.csproj` → 10/10; `MinecraftLauncher.exe --migrate` → esquema 3 → 4 con 16 archivos respaldados; `MinecraftLauncher.exe --selftest` → 30/30.

### ENTREGA 2 — Java Edition 2.0: diagnóstico y lanzamiento verificado (completada)

- `Models/JavaModels.cs`: `JavaDiagnosticsReport` y `JavaCandidateDiagnostics` con motivo real por el que cada runtime se acepta o descarta.
- `Services/JavaService.cs`: `DescribeJavaAsync(requiredMajor, preferredPath)` reutiliza el enumerador y `ProbeJavaAsync` existentes; error tipificado de estado, sin descargas simuladas.
- `ViewModels/JavaViewModel.cs`: “Detectar Java” explica ahora si los runtime modernos se descartan por compatibilidad con Java 8 y cuántos se descartaron, en lugar de un mensaje genérico.
- `App.xaml.cs`: flags `--java-diagnostics` (estado real de cada Java detectado) y `--java-launch-test` (inicia Minecraft Java real en directorio temporal, verifica el PID y detiene el proceso).
- `Services/SelfTestService.cs`: comprobación [31] de diagnóstico Java sin red y `RunJavaLaunchIntegrationAsync`.
- Investigación del hallazgo crítico del tráiler: en este equipo **sí hay Java 8 y Java 25**; 1.16.5 requiere Java 8 y se detecta correctamente. El flujo JUGAR del workspace Premium exige cuenta Microsoft con Minecraft y Client ID (`JavaViewModel.cs:1040-1059`), por lo que sin esa configuración no se inicia `javaw` **por diseño**, no por un fallo silencioso. Se conserva esa protección; se añaden diagnóstico y prueba real para distinguir ambos casos.
- Verificación: build 0/0; pruebas unitarias 10/10; `--java-diagnostics` → Java 8 compatible y Java 25 descartado por política legacy; `--java-launch-test` → PID 2184 iniciado y detenido; `--selftest` → 31/31.

### ENTREGA 9 (parcial) — XD Universe: rediseño completo del dashboard

- Referencia visual: `C:\Users\EVIL\Downloads\XD Launcher 2.0_ Centro de Mando Minecraft.png`; concepto reproducido con recursos propios del proyecto (fondos originales de `Assets/backgrounds`), sin imágenes protegidas.
- `Themes/XDUniverse.xaml`: paleta exacta (#050907, #0A110D, #39FF14, #00E676, #073B20, #F5FFF8, #82958A), gradientes, resplandores, paneles de cristal y estilos reutilizables (`XdPanel`, `XdOutlineButton`, `XdNeonButton`, `XdPlayButton`, `XdQuickCard`). Se fusiona después del tema activo para no romper el cambio de temas.
- `Views/HomeView.xaml`: reconstruido por completo — hero cinematográfico con carrusel real, tarjeta de cuenta con datos autenticados, seis accesos rápidos conectados, noticias oficiales, estadísticas reales/no disponibles, estado del sistema y barra inferior con botón JUGAR conectado a `MainActionCommand`.
- `MainWindow.xaml/.cs`: identidad XD UNIVERSE, buscador global funcional (Ctrl+K y Enter con coincidencias reales de navegación/versiones), notificaciones, ajustes rápidos y navegación sin recrear ViewModels.
- Módulos nuevos reales: `PerformanceViewModel`/`PerformanceView` (CPU, RAM, GPU, .NET y memoria del launcher), `BackupViewModel`/`BackupView` (ZIP reales y apertura de carpeta) y `ServersViewModel`/`ServersView` (favoritos persistentes y latencia TCP real). Registrados en `App.xaml` y `ShellViewModel` con ids `performance`, `backup`, `servers`, `themes`.
- `ShellViewModel.InitializeAsync` carga catálogo, instalación y mundos antes de mostrar el dashboard, eliminando estados falsos de “no instalado”.
- Animaciones escalonadas y hover con Storyboards/estilos; respetan `AnimationHelper.ReduceMotion`.
- Verificación: build 0/0; XD.Tests 10/10; `--selftest` 31/31; navegación real por los 12 módulos sin excepciones (`tools/verify-universe-interactions.ps1`); capturas 1920×1080 y 1280×720 (`captures/universe_home_*.png`). Se corrigió un binding TwoWay en `PerformanceView` detectado en la prueba de UI.

### ENTREGA 9 (rebuild) — Rebuild visual obligatorio XD Universe

- Causa del aspecto granate localizada: `settings.json` tenía `theme=Crimson` y `accent=Midnight`, que sobrescribía los recursos verdes. Se creó `Themes/XDUniverseTheme.xaml` (paleta #050907/#080F0B/#0D1912/#39FF14/#00E676/#00BFA5/#F5FFF8/#8B9A90), se registró como tema “XD Universe” en `ThemeManager`, se añadió el acento “Verde Neón” y el esquema de migración pasó a **v5**, que aplica tema y acento a instalaciones antiguas con copia previa.
- Referencia adicional `C:\Users\EVIL\Downloads\XDUniverseDashboard_WPF`: se tomó su composición (hero vectorial con emblema XD, tira de estado de 4 paneles, 2x2 de accesos, centro de control con JUGAR y franja inferior) y se adaptó a ViewModels/servicios reales en `Views/HomeView.xaml`.
- `Views/JavaView.xaml`: reconstruido como centro de administración — hero cinematográfico, panel de instalación con métricas reales, biblioteca en tarjetas (no tabla) y panel lateral de configuración con RAM, JVM, runtime, directorio y cargadores. Todos los comandos y bindings anteriores se conservaron.
- `Services/SelfTestService.cs` y `--selftest` siguen en 31/31; `XD.Tests` 10/10; compilación 0/0.
- Rectángulo negro investigado: captura exclusiva de la ventana con `PrintWindow` (`captures/universe_window_only.png`) demostró que **no pertenece al launcher**; provenía de una ventana multimedia externa superpuesta en la captura de pantalla completa. No se ocultó con paneles; se sustituyó la metodología de verificación por capturas de ventana.
- Navegación verificada a los 12 módulos sin excepciones; capturas `captures/universe_home_window.png` y `captures/universe_java_view.png`.

### CORRECCIÓN DE INTEGRACIÓN — Dashboard Inicio no aparecía al volver desde Java

- Causa: `MainWindow.TransitionToPage` mantenía la vista saliente en `PreviousPageHost` (ZIndex 2) y programaba la animación con `Dispatcher.BeginInvoke(..., DispatcherPriority.Render)`. Con el diálogo modal de la paleta de comandos abierto, esa animación se retrasaba y la vista anterior podía seguir.visible; además `PageHost.Opacity` podía quedar en 0 al competir con una animación retenida.
- Reparación en `MainWindow.xaml.cs:193`: se elimina el contenido saliente de forma inmediata, se asigna `PageHost.Content` con opacidad base 1 y se ejecuta `AnimatePage()` de forma síncrona; la selección de `NavList` se sincroniza explícitamente en `ViewModelOnPropertyChanged`.
- `App.xaml.cs`: al mostrar la shell se fuerza `Navigate("home")`; `OnboardingWindow.InitialSection` por defecto pasa de `java` a `home`.
- El ejecutable instalado en `C:\Program Files\Minecraft Bedrock Launcher` se actualizó con el actualizador propio del proyecto (`ACTUALIZAR_LAUNCHER_INSTALADO.bat`, elevado); `dist/MinecraftLauncher` quedó sincronizado.
- Verificación en el EXE instalado: al iniciar se muestra el dashboard Inicio; Java → Inicio muestra el dashboard con la selección correcta; Inicio → Java muestra la sección Java; `--selftest` 31/31. Capturas: `captures/home_return_probe.png` y `captures/universe_java_view.png`.

### XD UNIVERSE PREMIUM — Reconstrucción visual violeta

- No se encontró la segunda imagen (Dribbble) en disco; se implementó la especificación escrita: 70% estética premium de referencia, 20% identidad XD, 10% Minecraft.
- `Themes/XDUniversePremium.xaml`: paleta #0B0A10 / #15131D / #211D2B / #8B45FF / #A855F7 / #39FF14 / #F5F3FA / #9691A5. Registrada como tema “XD Universe Premium” con acento “Violeta Neón”; `SettingsService` migra el tema/acento antiguos automáticamente.
- `Themes/XDUniverse.xaml`: paneles y bordes violeta; el verde queda reservado para LAUNCH, estados activos y disponibilidad.
- `MainWindow.xaml/.cs`: rail lateral colapsable con iconos (indicador violeta, tooltips, transición), top bar compacta con enlaces reales a web/GitHub, alternar menú, notificaciones, descargas y controles de ventana; se ocultan las cabeceras de grupo cuando el rail está contraído.
- `Views/HomeView.xaml`: hero cinematográfico con versión/loader/estado reales y botón LAUNCH verde conectado a `MainActionCommand`, tarjeta de jugador con avatar real, tarjetas de acceso y noticias horizontales con datos del catálogo oficial.
- `ViewModels/HomeViewModel.cs`: `HeroVersionLabel`, `HeroLoaderLabel`, `HeroInstallState` alimentados por los ViewModels reales.
- Verificación: build 0/0, XD.Tests 10/10, `--selftest` correcto en v2.0.0, publicación/sincronización vía `tools/sync-installed.ps1` (SHA256 verificada), capturas `captures/premium_installed_home_window.png` y `captures/universe_java_view.png`.

### XD UNIVERSE 2.1 — Corrección obligatoria de distribución, encaje y selftest

- Motivo: la revisión anterior sobrecargó la shell con una segunda navegación superior, demasiados efectos y tarjetas que se desbordaban en 1366×768. Se eliminó el fondo global de Minecraft, las orbs/partículas, la top bar duplicada y los cambios improvisados posteriores a la captura fallida.
- Composición definitiva: rail lateral icon-only de 72 px con tooltips, top bar de 64 px, contenido 72%/28%, hero de ~300 px con LAUNCH y selector a la derecha, noticias de 150–190 px y accesos rápidos 2×2 conectados a la navegación real. Sin navegación duplicada y sin nuevos efectos.
- `App.xaml` carga `Themes/XDUniversePremium.xaml` directamente; la paleta se unificó a `#0C0B10`, `#17151F`, `#211E2B`, `#9146FF`, `#39FF14`, `#F5F3FA`, `#9993A5`. Violeta = identidad; verde = acciones/disponibilidad.
- `MainWindow.xaml/.cs`: barra superior compacta, controles de ventana, búsqueda Ctrl+K, notificaciones y transición sin dejar vistas salientes; `ShellViewModel` expone `PrimaryNavigation`, `ConnectionStatusText` y `ServersOnlineText`.
- `Views/HomeView.xaml/.cs` y `ViewModels/HomeViewModel.cs`: hero real con versión/loader, tarjeta de jugador, noticias del catálogo oficial y accesos Java/Bedrock/Mods/Servers; bindings `Mode=OneWay` para evitar escrituras falsas.
- `tools/verify-window-only.ps1`: acepta `-Width`/`-Height` y usa `SetWindowPos` sin maximizar; `captures/v21_1600_home_window.png` y `captures/v21_1366_home_window.png` confirman 1600×900 y 1366×768 exactos.
- Verificación de encaje por UI Automation en Debug y en el EXE instalado:
  - 1600×900: rail `x=91`, `y=115…463`, iconos 48×52; controles superiores `x=1496/1538/1582/1626`, `y=55`; LAUNCH `201,353 175×48`; selector `1003,369 190×32`; tarjetas `174/702` de 518×112; perfil `1253,141 386×13`.
  - 1366×768: rail `x=91`, `y=115…463`; controles `x=1262/1304/1348/1392`, `y=55`; LAUNCH `201,353 175×48`; selector `836,369 190×32`; tarjetas `174/619` de 435×112 con textos de 401 px; perfil `1086,141 319×13`.
- Corrección del `--selftest`: `LocalAuthBridge` enlazaba `[::1]` pero el probe usaba `127.0.0.1`, causando `No se puede establecer una conexión… (127.0.0.1:<puerto>)`. Se añadió `LoopbackHost` con resolución `localhost`/`[::1]`/`127.0.0.1` según los listeners reales y `SelfTestService` usa `http://{bridge.LoopbackHost}:{bridge.Port}`.
- Verificación final: build Debug y Release 0/0; `XD.Tests` 10/10; `--selftest` correcto en Debug y en el EXE instalado (31 comprobaciones, puente local 200/200); capturas instaladas `captures/v21_installed_1600_home_window.png` y `captures/v21_installed_1366_home_window.png`.
- Publicación/sincronización: `recovery/sync-report_20261128_163023.txt`, respaldo `recovery/installed_backup_20261128_163023`, `dist/MinecraftLauncher_Setup.exe` v2.0.0 SHA-256 `0262A8104CBFA1493ED279A3D5B8B51C995221A0A71A5FF52C0B3BD8E3B31A77`, DLL instalada SHA-256 `E0143C1115DE6F8AE4D4DBA992A78E149A7F4EC8EA1514C1DAEF21110C7F8044`.
- Punto de recuperación: `recovery/XD_2.1_visual_fix.tar.gz`. El duplicado histórico `C:\Program` (v1.3.6) se conserva intacto. No se publicó en GitHub Releases.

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
