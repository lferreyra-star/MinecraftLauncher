# XD Launcher 1.3.9 — Auditoría técnica y plan de migración a 2.0.0 “HYPER MEGA UPDATE”

> Documento de entrada obligatoria. Generado antes de modificar código de producción.
> Fecha: 2026-11-27. Estado del repositorio: `28bcee6` + cambios sin confirmar en `website/` y `PROMOCION_XD_LAUNCHER/` (no se han tocado).

---

## 0. Resumen ejecutivo

XD Launcher 1.x **no es un prototipo**: es una aplicación WPF/C# real de ~26.700 líneas de código y ~8.300 de XAML con 30 pruebas de integración internas. La decisión correcta es **evolucionarlo**, no reescribirlo. La base funciona y compila; lo que falta es arquitectura (todo está acoplado en un único proyecto, sin DI, sin pruebas unitarias, sin solución),algunas brechas funcionales reales y un sistema de publicación sin recuperación ante fallos.

Hallazgo crítico (investigado y resuelto en la entrega 2): **la evidencia de QA del tráiler indicaba que JUGAR no iniciaba `javaw` y que “Detectar Java” fallaba**. En este equipo hay Java 8 y Java 25 (`--java-diagnostics`), 1.16.5 detecta Java 8 correctamente y `--java-launch-test` inició el proceso real (PID 2184). El escenario del tráiler corresponde al workspace **Premium**, que exige cuenta Microsoft con Minecraft y Client ID antes de lanzar (`JavaViewModel.cs:1040-1059`): no iniciar el juego sin esa configuración es una protección intencionada. Se añadió diagnóstico explícito y una prueba de lanzamiento real; **no se ha relajado la autenticación**.

Segundo hallazgo crítico: **no hay ningún sistema de migración de datos**. La carpeta de datos ya es `%APPDATA%\XDLauncher` y el esquema de ajustes es `SchemaVersion=3`; 2.0 debe migrar a un esquema superior con copia de seguridad previa, sin borrar nada.

Tercero: la documentación del propio repositorio está desactualizada y se contradice (README dice que los loaders Java “no están implementados”; el código sí los implementa; informes antiguos citan archivos de temas que ya no existen). El plan 2.0 debe ser la fuente única de verdad.

**Veredicto:** se autoriza el desarrollo por entregas. **No se publicará 2.0.0** hasta cumplir los 13 criterios de la sección 9.

---

## 1. Estado real verificado en esta sesión

| Comprobación | Resultado |
|---|---|
| `dotnet --list-sdks` | SDK 11.0.100 instalado |
| `dotnet build src/XDLauncher/XDLauncher.csproj -c Debug -p:Platform=x64` | **0 errores, 6 advertencias** (idénticas a las documentadas) |
| Destino de compilación | `net10.0-windows10.0.19041.0`, `win-x64`, WPF, `AssemblyName=MinecraftLauncher`, versión `1.3.9` |
| `git status --short` | 3 archivos de `website/` modificados y `PROMOCION_XD_LAUNCHER/` sin seguimiento (preexistentes; intactos) |
| `--selftest` | **No ejecutado todavía en esta sesión**; 30 comprobaciones documentadas en `PLAN_EVOLUCION_XD.md:56-59` |
| Proyecto de pruebas unitarias / CI | **Inexistente** |
| Paquetes NuGet | **Ninguno** (`PackageReference`: 0). Solo BCL, WinRT y P/Invoke |
| Acceso a red | No verificado en esta sesión; el QA previo informó que la web pública no respondía desde el entorno de generación |

---

## 2. Arquitectura actual (inventario)

### 2.1 Estructura

```
xD/
├─ src/XDLauncher/                 aplicación WPF (único proyecto productivo)
│  ├─ Core/                       5 archivos: Commands, Converters, AnimationHelper, ObservableObject, DiagnosticService
│  ├─ Services/                   35 servicios
│  ├─ ViewModels/                 16 ViewModels / estados
│  ├─ Views/ + Views/Dialogs/     26 code-behind + 25 XAML
│  ├─ Models/                     3 archivos de modelos
│  ├─ Themes/                     11 diccionarios XAML (Shared + 10 temas)
│  └─ Assets/                     icono, logo, avatar, 12 fondos
├─ installer/                      Inno Setup 6 (.iss, 219 líneas)
├─ website/                        sitio estático + Firebase JS + reglas Firestore
├─ tools/                          84 scripts de captura/verificación/release + AssetGen
├─ dist/                           publicaciones e instalador (ignorado por git)
├─ captures/                       162 capturas de evidencia
└─ PROMOCION_XD_LAUNCHER/          tráiler, Shorts, miniatura y fuentes (sin confirmar)
```

### 2.2 Servicios por área (rutas relativas a `src/XDLauncher/`)

| Área | Archivos principales |
|---|---|
| Arranque / composición | `Program.cs:7`, `App.xaml.cs:23-148` (registro manual de servicios, mutex, protocolo, splash, sesión), `MainWindow.xaml.cs`, `ViewModels/ShellViewModel.cs:28-120` |
| Autenticación XD (Firebase) | `Services/XdAuthService.cs:81-92`, `Services/LocalAuthBridge.cs:27-28,155-186`, `Services/XdSessionStore.cs`, `Services/SessionHandoff.cs`, `website/js/main.js:254-322` |
| Autenticación Microsoft | `Services/AuthService.cs:53-58,142-183,276-333` (device code → XSTS → Minecraft), `Services/AccountStore.cs:84-161` (DPAPI) |
| Java | `Services/JavaService.cs` (1.905 líneas), `JavaWorkspace.cs`, `LoaderInstallerService.cs`, `JavaResourceService.cs`, `ViewModels/JavaViewModel.cs` (1.558), `Models/JavaModels.cs` |
| Mods | `Services/ModrinthService.cs`, `ModInstallService.cs`, `ViewModels/ModsCenterViewModel.cs` |
| Bedrock | `Services/GameService.cs`, `AddonService.cs` (944), `BedrockWorldService.cs`, `ViewModels/GameState.cs`, `AddonsViewModel.cs` |
| Mobile | `Services/AdbService.cs` (652), `ScrcpyService.cs` (518), `InputMappingService.cs`, `TouchInputService.cs`, `ViewModels/MobileConnectState.cs` (988), `Views/Controls/ScrcpyHost.cs` |
| Descargas | `Services/DownloadService.cs` (rangos HTTP, SHA-256), `MinecraftDownloadService.cs`, `Services/ProcessRunner.cs`, `FileOps.cs` |
| Actualización | `Services/UpdateCheckService.cs:99-158` (GitHub releases/latest), `UpdateService.cs:20-46` (instalador silencioso) |
| Ajustes / UI / diagnóstico | `SettingsService.cs:41-93` (`SchemaVersion=3`), `Paths.cs:13-79`, `ToastHub.cs`, `SystemInfoService.cs`, `LogService.cs:73-82` (redacción de secretos), `DiagnosticService.cs`, `SelfTestService.cs` (1.202 líneas, 30 pruebas) |

### 2.3 Almacenamiento

Raíz: `%APPDATA%\XDLauncher` (`Paths.cs:13-14`), redirigible mediante `data.path.txt` junto al ejecutable (implementado en el instalador y `Paths.cs:20-41`).

| Dato | Archivo | Protección |
|---|---|---|
| Ajustes | `settings.json` (JSON, atómico) | Texto plano |
| Sesión XD | `xd-session.json` | DPAPI (id/refresh token) |
| Cuenta Microsoft/Xbox | `account.json` | DPAPI (`CryptProtectData`/`CryptUnprotectData`) |
| Perfiles Java, manifests, mods, modpacks | `MinecraftLauncher/{Premium,NoPremium}/…` | Texto plano |
| Herramientas ADB/scrcpy | `tools/android/`, `tools/scrcpy/` | Texto plano, sobreviven a actualizaciones |
| Logs | `logs/launcher-yyyyMMdd.log` | Redacción de JWT/Bearer/tokens al escribir |
| Backups, caché, fondos, avatares | `backups/`, `cache/`, `backgrounds/`, `avatars/` | Texto plano |

No se almacenan contraseñas en texto plano. El API key de Firebase es público por diseño (cliente), no un secreto.

---

## 3. Clasificación: conservar / mejorar / sustituir

### Conservar (código funcional, no se reescribe)

| Componente | Justificación |
|---|---|
| `JavaService.cs`, `LoaderInstallerService.cs` | Manifiestos oficiales Mojang, verificación SHA-1, cuatro loaders con instaladores oficiales. Reescribirlos sería un retroceso. |
| `DownloadService.cs` | Rangos HTTP, progreso y SHA-256 ya funcionan; se envolverá en el nuevo motor, no se reemplaza. |
| `AdbService.cs`, `ScrcpyService.cs`, `InputMappingService.cs` | ADB/scrcpy reales; no sustituir por simulación. |
| `GameService.cs`, `AddonService.cs`, `BedrockWorldService.cs` | PackageManager/COM y gestión de addons dentro de las restricciones de Microsoft Store. |
| `ModrinthService.cs`, `ModInstallService.cs` | API autorizada, hashes y dependencias reales. |
| `LogService.cs` (redacción), `AccountStore.cs`/`XdSessionStore.cs` (DPAPI) | Seguridad ya correcta; se amplía, no se cambia. |
| 10 temas XAML y `AnimationHelper.cs` | Activo visual reutilizable para XD Universe. |
| `SelfTestService.cs` | 30 pruebas de integración: base para el arnés 2.0. |

### Mejorar

| Componente | Mejora requerida |
|---|---|
| `App.xaml.cs` (624 líneas) | Dividir composición, arranque, sesión y protocolo; sustituir el “DI a mano” por un contenedor explícito. |
| `SettingsService.cs` | Esquema v4 con migración validada y copia previa; separar preferencias de secretos. |
| `JavaViewModel.cs` (1.558 líneas) | Extraer Version Manager / Profile Manager / Java Manager en servicios independientes. |
| `ModsCenterViewModel.cs` (809) | Separar catálogo, biblioteca y modpacks; añadir proveedor CurseForge **solo con API key autorizada**. |
| `MobileConnectState.cs` (988) | Extraer estados de dispositivo/streaming/transferencia; APK install real vía `adb install`, nunca simulado. |
| `UpdateService.cs` (48) | Reintentos, verificación, rollback y UI de ajustes. |
| `DownloadService.cs` | Cola concurrente limitada, cancelación, SHA-256 para **todos** los archivos, control de espacio libre. |
| `DiagnosticService.cs` | Diagnósticos estructurados con códigos de error y exportación segura (sin PII). |
| README e informes | Conciliar contradicciones; fuente única de verdad = este documento + `PLAN_EVOLUCION_XD.md` actualizado. |

### Sustituir (justificado)

| Componente | Sustituto | Justificación |
|---|---|---|
| Composición ad hoc en `App.xaml.cs` | `XD.Core` (contratos) + `XD.Infrastructure` (implementaciones) + contenedor explícito | Hoy no hay forma de testear un servicio sin arrancar WPF ni inyectar dependencias. |
| Logging de texto libre | `ILogger` estructurado (nivel + evento + campos) sobre `LogService` | Necesario para diagnosticar fallos reales sin exponer tokens; conserva la redacción actual. |
| Excepciones genéricas / `MessageBox` dispersos | `Result<T>` + `AppError` con códigos y `ErrorCenter` centralizado | Evita ocultar errores y permite pruebas deterministas. |
| Botones de Store que solo abren URI | Flujo explícito “Abrir Microsoft Store” con estado real | No se puede instalar desde la app respetando las restricciones de Microsoft; la sustitución es honestidad funcional, no simulación. |
| `LocalAuthBridge` con servidor loopback artesanal | Mantener el protocolo, migrar a PKCE con `code_verifier` y validación estricta de `state` | El flujo actual usa nonce y SDK JS; PKCE es el mecanismo oficial para cliente público. **MSAL no está instalado**; se evaluará su incorporación en la entrega 10 si hay restore disponible. |
| `--selftest` como única prueba | Proyecto `XD.Tests` sin dependencias externas + `--selftest` de integración | No hay CI ni pruebas unitarias; se añaden ambas capas. |

---

## 4. Brechas funcionales reales (no declarar como terminadas)

| Área | Brecha | Impacto |
|---|---|---|
| Java | **JUGAR no inició `javaw` y “Detectar Java” falló en el QA del tráiler** (`QA_REPORTE.md:9-10,24`) | CRÍTICO. Bloquea entregas 2 y 10. |
| Java | Detección de runtime: no cubre instalaciones típicas (Java 8/17/21 de Oracle, Temurin, Microsoft, Android Studio) ni `JAVA_HOME` | Media. |
| Bedrock | Comprobación de versión heurística | Media; no es falsa, pero no es definitiva. |
| Mobile | Instalación de APK no implementada; calibración letterbox imprecisa | Media; requiere dispositivo real para validar. |
| Mods | CurseForge sin integración autorizada | Media; no se puede inventar API. |
| Descargas | Sin cola concurrente limitada ni SHA-256 general | Alta para 2.0. |
| Actualizaciones | Sin reintento, rollback ni ajustes de UI | Alta para 2.0. |
| Autenticación | Renovación programada de tokens pendiente; pila Microsoft depende de un Client ID que el usuario debe configurar | Alta. |
| Pruebas | Sin proyecto unitario ni CI | Alta. |
| Rendimiento | Sin medición antes/después; QA previo no pudo verificar JUGAR | Alta. |

Errores documentados ya corregidos en 1.x (no reintroducir): bucle infinito del puente Google, transformadas XAML inválidas, falso éxito al lanzar Bedrock, hash del release, bindings rotos, toggle invertido, caché BAML obsoleta, processes scrcpy ajenos.

---

## 5. Arquitectura objetivo XD Core 2.0

```
src/XD.Core         (net10.0, sin WPF)     — contratos: IAppLogger, IAppPaths, IHttpClient,
                                              IDownloadEngine, ISecureStore, IClock,
                                              Result<T>, AppError/ErrorCode,
                                              IServiceContainer, ICancelableOperation
src/XD.Infrastructure (net10.0, sin WPF)  — implementaciones: StructuredFileLogger,
                                              AppPaths, HttpClientGateway, DownloadEngine,
                                              DpapiSecureStore, MigrationService,
                                              ServiceContainer, DiagnosticsService
src/XDLauncher       (net10.0-windows WPF) — Views/ViewModels + Services actuales,
                                              adaptados a los contratos de Core
tests/XD.Tests       (net10.0, consola)    — arnés de aserciones propio, sin NuGet
XDLauncher.sln                              — solución única para build y CI
```

Reglas: dependencias de `Core` hacia afuera, nunca al revés; `Infrastructure` depende de `Core`; la app compone; las Views no contienen lógica de negocio; `CancellationToken` en toda operación de E/S; un único `ErrorCenter` decide cómo se muestra un error; **ningún proveedor externo se inventa**: Modrinth, Mojang, Microsoft, Google/ADB y GitHub tal cual.

Si el restore de NuGet no está disponible, el contenedor y el marco de pruebas se implementan con BCL (sin dependencias), para no bloquear el desarrollo.

---

## 6. Plan de migración de datos 1.x → 2.0.0 (obligatorio)

1. **Descubrimiento:** localizar raíz activa (`data.path.txt` o `%APPDATA%\XDLauncher`) y detectar versión del esquema (`settings.json.SchemaVersion=3`) y si existen perfiles, mods, mundos y backups.
2. **Copia de seguridad previa:** ZIP con timestamp en `backups/migration/XD_1.x_<fecha>.zip` de `settings.json`, `account.json`, `xd-session.json`, `MinecraftLauncher/`, `library/`, `backups/` y `data.path.txt`. Si falla la copia, **no se modifica nada** y se informa.
3. **Migración:** `SchemaVersion 3 → 4`, añadiendo campos nuevos con valores por defecto; se conservan todos los campos desconocidos (forward-compatible). Cada archivo migrado se escribe de forma atómica; el original se renombra a `.v1.bak`, nunca se borra.
4. **Sesiones:** solo se migran si el token DPAPI se descifra con el mismo usuario de Windows; si no, se conserva el archivo y se pide iniciar sesión de nuevo. Nunca se reescriben tokens a logs.
5. **Validación:** reabrir los JSON migrados y comparar recuentos (perfiles, mods, mundos) con el inventario previo.
6. **Informe:** `migration-report.json` + notificación en la UI con éxitos, omitidos y errores. Si algo no se pudo migrar, los datos originales permanecen y se explica el motivo.
7. **Sin borrado:** 2.0.0 no elimina `MinecraftLauncher/Premium`, `NoPremium`, ni carpetas antiguas del instalador.

---

## 7. Entregas (alcance y puerta de salida)

| # | Entrega | Resultado verificable |
|---|---|---|
| 1 | Auditoría, arquitectura y estabilidad | Este informe + solución + Core/Infrastructure + pruebas + build limpio + línea base `--selftest` |
| 2 | XD Core 2.0 | DI, errores centralizados, logs estructurados, cancelación, migrador con backup, pruebas unitarias |
| 3 | Java Edition 2.0 | Reparar detección de Java/JUGAR; version/profile/runtime managers; loaders; selftest de lanzamiento real |
| 4 | Mods, loaders y modpacks | Catálogo/biblioteca separados; verificación; CurseForge solo si hay API autorizada |
| 5 | Bedrock 2.0 | Inventario real de mundos/addons, diagnóstico y cumplimiento Store |
| 6 | Mobile Connect 2.0 | ADB USB/Wi-Fi real, scrcpy, transferencias, APK real, estado real |
| 7 | XD Profile, Servers, Performance | Datos reales del sistema/servidor; sin FPS inventados |
| 8 | Download Engine y Updater | Cola limitada, pausa/reanudar, SHA-256 general, reintentos, rollback |
| 9 | XD Universe 2.0 | Identidad “XD UNIVERSE”, tema neón, animaciones con reduced-motion |
| 10 | Migración, seguridad, pruebas e instalador | Migración validada, instalador limpio, firma si hay certificado, release notes |

Cada entrega: analizar → planificar → implementar → compilar → probar → corregir → documentar → punto de recuperación. **No se avanza con errores críticos abiertos.**

---

## 8. Decisiones de producto e identidad

- Nombre: **XD Launcher 2.0.0 — HYPER MEGA UPDATE**. Identidad **XD UNIVERSE**. Lema: *ONE LAUNCHER. EVERY WORLD. UNLIMITED POSSIBILITIES.*
- Paleta: negro profundo, verde neón, verde energético, acentos tecnológicos e iluminación ambiental.
- La interfaz no copiará a Battly, SKLauncher ni TLauncher; se apoya en los temas propios existentes y en un nuevo sistema visual con personalidad propia.
- Campaña de lanzamiento: *XD LAUNCHER 2.0.0 — THE NEXT GENERATION* (instalador, logotipo animado, web, tráiler, GitHub Releases, notas de versión y demo real). Todo material promocional debe mostrar **funciones reales grabadas**, nunca simulaciones.

---

## 9. Criterios de lanzamiento (no negociables)

1. Compila con 0 errores y **0 advertencias nuevas**.
2. `XD.Tests` pasa y `--selftest` pasa sin regresiones.
3. Java Edition: JUGAR inicia el juego real en el entorno de prueba.
4. Bedrock funciona dentro de la compatibilidad soportada (sin tocar paquetes protegidos).
5. Mobile Connect validado con dispositivo Android real.
6. Módulos implementados integrados en navegación y sin botones decorativos.
7. Descargas confiables (SHA-256, reanudación, cancelación).
8. Autenticación segura (tokens DPAPI, sin secretos en logs, renovación).
9. Actualizador probado con paquete de prueba y rollback.
10. Migración preserva cuentas, perfiles, mods, configuraciones, mundos y backups.
11. Instalador probado en equipo limpio (Windows 10 y 11).
12. Sin errores críticos conocidos.
13. Publicación solo tras verificación; **no se publica 2.0.0 antes de tiempo**.

---

## 10. Estado actual del trabajo

- [x] Auditoría y plan técnico (este documento).
- [x] Verificación de compilación de la línea base.
- [x] Punto de recuperación y `--selftest` de línea base (30/30).
- [x] ENTREGA 1 (arquitectura y estabilidad): solución, Core, Infrastructure, XD.Tests 10/10, build 0/0, migración v3→v4 ejecutada con respaldo.
- [x] ENTREGA 2 (Java Edition 2.0): diagnóstico real de runtimes, `--java-launch-test` verificado, selftest 31/31.
- [ ] Entregas 3-10.
