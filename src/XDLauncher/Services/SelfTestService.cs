using System.Diagnostics;
using System.Net.Http;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using XdLauncher.Core;
using XdLauncher.Models;
using XdLauncher.ViewModels;
using XdLauncher.Views;

namespace XdLauncher.Services;

/// <summary>Headless diagnostic used by --selftest. It never launches Minecraft.</summary>
public sealed class SelfTestService
{
    private readonly StringBuilder _output = new();

    public async Task<int> RunAsync(CancellationToken cancellationToken = default)
    {
        var failures = 0;
        Line("XD Launcher · autodiagnóstico");
        Line("========================================");
        Line($"Fecha: {DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}");
        Line($"Producto: {AppInfo.ProductName} {AppInfo.FullVersion}");
        Line($"Sistema: {Environment.OSVersion.VersionString} · {Environment.OSVersion.Version} · {Environment.OSVersion.Platform}");
        Line($"Runtime: .NET {Environment.Version} · {System.Runtime.InteropServices.RuntimeInformation.OSArchitecture}");
        Line($"Equipo: {Environment.MachineName} · usuario {Environment.UserName}");
        Line($"Elevación: {(IsElevated() ? "sí" : "no")}");
        Line($"Directorio de la aplicación: {AppContext.BaseDirectory}");
        Line($"Datos del launcher: {Paths.AppDataRoot}");
        Line(string.Empty);

        Line("[1] Almacenamiento");
        try
        {
            Paths.EnsureLauncherDirectories();
            var probe = Path.Combine(Paths.AppDataRoot, $".write-test-{Guid.NewGuid():N}");
            await File.WriteAllTextAsync(probe, "ok", cancellationToken);
            File.Delete(probe);
            Pass("Carpeta de datos escribible.");
        }
        catch (Exception ex)
        {
            Fail("No se puede escribir en la carpeta de datos: " + ex.Message);
            failures++;
        }

        Line(string.Empty);
        Line("[2] DPAPI (protección de tokens)");
        try
        {
            const string secret = "xd-launcher-selftest";
            var protectedBytes = AccountStore.Protect(secret);
            var roundTrip = AccountStore.Unprotect(protectedBytes);
            if (roundTrip == secret)
                Pass("Cifrado y descifrado DPAPI para el usuario actual.");
            else
            {
                Fail("DPAPI devolvió un valor distinto.");
                failures++;
            }
        }
        catch (Exception ex)
        {
            Fail("DPAPI no disponible: " + ex.Message);
            failures++;
        }

        Line(string.Empty);
        Line("[3] Configuración");
        try
        {
            var settings = new SettingsService();
            Line($"  Tema: {settings.Settings.Theme} · acento: {settings.Settings.Accent} · fondo: {settings.Settings.BackgroundId}");
            Line($"  Inicio con Windows: {(StartupService.IsEnabled() ? "activado" : "desactivado")}");
            Line($"  Client ID de Microsoft configurado: {(string.IsNullOrWhiteSpace(settings.Settings.MicrosoftClientId) ? "no" : "sí")}");
            Pass("settings.json cargado.");
        }
        catch (Exception ex)
        {
            Fail("No se pudo cargar la configuración: " + ex.Message);
            failures++;
        }

        Line(string.Empty);
        Line("[4] Detección de Minecraft (PackageManager)");
        GameSnapshot snapshot = new();
        try
        {
            var game = new GameService();
            snapshot = await game.DetectAsync();
            if (snapshot.Error is { Length: > 0 })
            {
                Fail("Error de detección: " + snapshot.Error);
                failures++;
            }
            else if (snapshot.Installations.Count == 0)
                Line("  No hay una instalación de Minecraft en este equipo (resultado esperado si no está comprado/instalado).");
            else
            {
                foreach (var installation in snapshot.Installations)
                {
                    Line($"  {installation.DisplayName}");
                    Line($"    Versión: {installation.Version} · canal: {installation.ChannelLabel} · {installation.Architecture}");
                    Line($"    Paquete: {installation.PackageFullName}");
                    Line($"    Estado: {installation.PackageStatus} · firma: {installation.SignatureKind}");
                    Line($"    Instalado: {installation.InstalledDate.ToLocalTime():yyyy-MM-dd HH:mm} · AUMID: {installation.Aumid}");
                    Line($"    Componentes: {installation.Components.Count(c => c.IsInstalled)}/{installation.Components.Count} · faltan {installation.MissingRequiredCount} obligatorios");
                    foreach (var check in installation.Components)
                        Line($"      - {check.Name}: {check.StateLabel}{(string.IsNullOrWhiteSpace(check.Version) ? string.Empty : " · " + check.Version)}");
                }
                Pass($"Detección correcta: {snapshot.Installations.Count} instalación(es). Minecraft en ejecución: {(snapshot.IsGameRunning ? "sí" : "no")}.");
            }
        }
        catch (Exception ex)
        {
            Fail("La detección produjo una excepción: " + ex.Message);
            failures++;
        }

        Line(string.Empty);
        Line("[5] Activación COM");
        try
        {
            // The class is registered by CLSID; its ProgID is not present on every Windows build.
            var type = Type.GetTypeFromCLSID(new Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C"));
            if (type is null)
            {
                Fail("ApplicationActivationManager no está registrado.");
                failures++;
            }
            else
            {
                var instance = Activator.CreateInstance(type);
                if (instance is null)
                {
                    Fail("No se pudo crear ApplicationActivationManager.");
                    failures++;
                }
                else
                {
                    System.Runtime.InteropServices.Marshal.FinalReleaseComObject(instance);
                    Pass("ApplicationActivationManager disponible.");
                }
            }
        }
        catch (Exception ex)
        {
            Fail("No se pudo instanciar ApplicationActivationManager: " + ex.Message);
            failures++;
        }

        Line(string.Empty);
        Line("[6] Catálogo de Microsoft Store");
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(25));
            var catalog = new StoreCatalogService();
            var product = await catalog.GetProductAsync(force: true, timeout.Token);
            if (product is null)
            {
                Fail("No se pudo obtener metadatos del catálogo (sin conexión o servicio bloqueado).");
                failures++;
            }
            else
            {
                Line($"  Producto: {product.Title}");
                Line($"  Última actualización del catálogo: {product.LastUpdated?.ToLocalTime():yyyy-MM-dd HH:mm} ({(product.LastUpdated is null ? "no indicada" : "oficial")})");
                Line($"  Notas: {(string.IsNullOrWhiteSpace(product.Notes) ? "sin notas" : product.Notes.Length + " caracteres")}");
                Line($"  Imágenes: {product.ImageUrls.Count}");
                Pass("Catálogo oficial consultado.");
            }
        }
        catch (Exception ex)
        {
            Fail("Error consultando el catálogo: " + ex.Message);
            failures++;
        }

        Line(string.Empty);
        Line("[7] Complementos");
        try
        {
            var addons = new AddonService();
            var installed = addons.ScanInstalled();
            var library = addons.ScanLibrary();
            Line($"  Instalados: {installed.Count} · biblioteca: {library.Count}");
            Line($"  Carpetas com.mojang: {string.Join(", ", Paths.ExistingComMojangPaths().DefaultIfEmpty("ninguna"))}");
            Pass("Exploración de complementos completada.");
        }
        catch (Exception ex)
        {
            Fail("Error explorando complementos: " + ex.Message);
            failures++;
        }

        Line(string.Empty);
        Line("[8] Comprobación de actualizaciones");
        try
        {
            if (snapshot.Primary is null)
                Line("  Omitida: no hay instalación local.");
            else
            {
                var catalog = new StoreCatalogService();
                var product = await catalog.GetProductAsync(force: false, cancellationToken);
                var update = new GameService().ComputeUpdate(snapshot.Primary, product);
                Line($"  {update.StatusText}: {update.Detail}");
            }
            Pass("Lógica de actualización ejecutada.");
        }
        catch (Exception ex)
        {
            Fail("Error comprobando actualizaciones: " + ex.Message);
            failures++;
        }

        Line(string.Empty);
        Line("[9] Cuenta de XD Launcher (autenticación real)");
        try
        {
            var auth = new XdAuthService();
            var online = await auth.PingAsync(cancellationToken);
            Line($"  Servidor de autenticación: {(online ? "en línea" : "sin conexión")}");

            var stored = XdSessionStore.Load();
            if (stored is null)
            {
                Line("  Sesión local: ninguna (el launcher pedirá iniciar sesión).");
                Pass("Sistema de autenticación de XD Launcher accesible.");
            }
            else
            {
                var refreshToken = XdSessionStore.UnprotectToken(stored.ProtectedRefreshToken);
                if (string.IsNullOrWhiteSpace(refreshToken))
                {
                    Fail("La sesión guardada no tiene token de actualización legible.");
                    failures++;
                }
                else
                {
                    var account = await auth.RefreshAsync(refreshToken, cancellationToken);
                    Line($"  Sesión guardada: {account.Email}");
                    Line($"  Nombre del servidor: {account.DisplayName ?? "—"}");
                    Line($"  UID: {account.UserId}");
                    var profile = await auth.FetchProfileAsync(account, cancellationToken);
                    Line($"  Perfil Firestore: {(profile is null ? "sin documento" : profile.Name)}");
                    Pass("Sesión de XD Launcher validada contra el servidor.");
                }
            }
        }
        catch (Exception ex)
        {
            Fail("Error validando la cuenta de XD Launcher: " + ex.Message);
            failures++;
        }

        Line(string.Empty);
        Line("[10] Puente local de Google (handoff y timeout)");
        try
        {
            using var bridge = new LocalAuthBridge();
            using var http = new HttpClient
            {
                BaseAddress = new Uri($"http://{bridge.LoopbackHost}:{bridge.Port}"),
                Timeout = TimeSpan.FromSeconds(10)
            };

            var pending = bridge.RequestGoogleTokenAsync(TimeSpan.FromSeconds(8), cancellationToken,
                openBrowser: false);
            await Task.Delay(150, cancellationToken);

            var page = await http.GetAsync("/", cancellationToken);
            var health = await http.GetAsync("/health", cancellationToken);
            Line($"  Página local: {(int)page.StatusCode} · health: {(int)health.StatusCode}");

            var wrongJson = JsonSerializer.Serialize(new { session = "nonce-incorrecto", token = "x" });
            using var wrongContent = new StringContent(wrongJson, Encoding.UTF8, "application/json");
            var wrong = await http.PostAsync("/token", wrongContent, cancellationToken);
            if (wrong.StatusCode == System.Net.HttpStatusCode.Forbidden)
                Pass("El endpoint de token rechaza nonces desconocidos.");
            else
            {
                Fail($"El endpoint de token aceptó un nonce inválido ({(int)wrong.StatusCode}).");
                failures++;
            }

            var goodJson = JsonSerializer.Serialize(new
            {
                session = bridge.Session,
                token = "token-de-autodiagnostico",
                refreshToken = "refresh-de-autodiagnostico"
            });
            using var goodContent = new StringContent(goodJson, Encoding.UTF8, "application/json");
            var delivered = await http.PostAsync("/token", goodContent, cancellationToken);
            var result = await pending.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
            if (delivered.IsSuccessStatusCode &&
                result.IdToken == "token-de-autodiagnostico" &&
                result.RefreshToken == "refresh-de-autodiagnostico")
                Pass("El token y el refresh token llegan al launcher por el puente local.");
            else
            {
                Fail("El puente no entregó el token esperado.");
                failures++;
            }

            using (var timeoutBridge = new LocalAuthBridge())
            {
                var clock = Stopwatch.StartNew();
                try
                {
                    await timeoutBridge.RequestGoogleTokenAsync(TimeSpan.FromMilliseconds(400),
                        cancellationToken, openBrowser: false);
                    Fail("La espera del puente no terminó con TimeoutException.");
                    failures++;
                }
                catch (TimeoutException)
                {
                    if (clock.Elapsed < TimeSpan.FromSeconds(4))
                        Pass($"El timeout del puente completa la espera en {clock.ElapsedMilliseconds} ms.");
                    else
                    {
                        Fail($"El timeout del puente tardó demasiado ({clock.ElapsedMilliseconds} ms).");
                        failures++;
                    }
                }
            }

            using (var cancelBridge = new LocalAuthBridge())
            {
                var clock = Stopwatch.StartNew();
                var waiting = cancelBridge.RequestGoogleTokenAsync(TimeSpan.FromSeconds(10),
                    cancellationToken, openBrowser: false);
                await Task.Delay(150, cancellationToken);
                cancelBridge.Cancel();
                try
                {
                    await waiting.WaitAsync(TimeSpan.FromSeconds(4), cancellationToken);
                    Fail("La cancelación del puente no terminó la espera.");
                    failures++;
                }
                catch (OperationCanceledException)
                {
                    Pass($"La cancelación del puente termina la espera en {clock.ElapsedMilliseconds} ms.");
                }
            }
        }
        catch (Exception ex)
        {
            Fail("Error probando el puente local de Google: " + ex.Message);
            failures++;
        }

        Line(string.Empty);
        Line("[11] Minecraft Java Edition · Premium / No-Premium");
        try
        {
            var premiumWorkspace = Paths.CreatePremiumJavaWorkspace();
            var noPremiumWorkspace = Paths.CreateNoPremiumJavaWorkspace();
            premiumWorkspace.EnsureDirectories();
            noPremiumWorkspace.EnsureDirectories();

            Line($"  Workspace Premium: {premiumWorkspace.Root}");
            Line($"  Workspace No-Premium: {noPremiumWorkspace.Root}");
            if (premiumWorkspace.Root.Equals(noPremiumWorkspace.Root, StringComparison.OrdinalIgnoreCase) ||
                premiumWorkspace.Root.StartsWith(noPremiumWorkspace.Root, StringComparison.OrdinalIgnoreCase) ||
                noPremiumWorkspace.Root.StartsWith(premiumWorkspace.Root, StringComparison.OrdinalIgnoreCase))
            {
                Fail("Los workspaces Premium y No-Premium comparten rutas.");
                failures++;
            }
            else
            {
                Pass("Los workspaces usan directorios independientes.");
            }

            var java = new JavaService(premiumWorkspace);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(30));

            var manifest = await java.GetManifestAsync(force: true, timeout.Token);
            Line($"  Versiones en el manifiesto: {manifest.Versions.Count} · última release: {manifest.LatestRelease ?? "desconocida"}");
            Line($"  Versiones instaladas (Premium): {(java.GetInstalledVersionIds().Count == 0 ? "ninguna" : string.Join(", ", java.GetInstalledVersionIds()))}");
            Line($"  Versiones instaladas (No-Premium): {(new JavaService(noPremiumWorkspace).GetInstalledVersionIds().Count == 0 ? "ninguna" : string.Join(", ", new JavaService(noPremiumWorkspace).GetInstalledVersionIds()))}");

            var uuid = JavaService.OfflineUuid("Jugador");
            var uuidAgain = JavaService.OfflineUuid("Jugador");
            if (uuid == uuidAgain && uuid.Length == 36 && uuid[14] == '3' &&
                uuid[19] is '8' or '9' or 'a' or 'b')
                Pass("UUID offline determinista con formato Java válido.");
            else
            {
                Fail("El UUID offline no tiene el formato esperado.");
                failures++;
            }

            var runtime = await java.DetectJavaAsync(17, null, timeout.Token);
            if (runtime is null)
                Line("  No hay Java 17+ de 64 bits instalado; el launcher descargará el runtime oficial al jugar.");
            else
                Line($"  Java detectado: {runtime.MajorVersion} ({runtime.VersionText}) · {runtime.Path}");

            var fabricRoot = "https://meta.fabricmc.net/v2/versions/loader/" + manifest.LatestRelease;
            var fabricCatalog = await DownloadService.TryDownloadTextAsync(fabricRoot, timeout.Token);
            if (!string.IsNullOrWhiteSpace(fabricCatalog) && fabricCatalog.Contains("\"loader\"", StringComparison.Ordinal))
                Pass("Catálogo oficial de Fabric consultado.");
            else
            {
                Fail("No se pudo consultar el catálogo de Fabric.");
                failures++;
            }

            var tempPremiumRoot = Path.Combine(Paths.CacheDirectory, "selftest-premium");
            var tempNoPremiumRoot = Path.Combine(Paths.CacheDirectory, "selftest-nonpremium");
            try
            {
                var premiumStore = new JavaProfileStore(
                    new JavaWorkspace(JavaWorkspaceKind.Premium, tempPremiumRoot));
                var noPremiumStore = new JavaProfileStore(
                    new JavaWorkspace(JavaWorkspaceKind.NoPremium, tempNoPremiumRoot));

                var profile = premiumStore.GetOrCreate("1.20.1");
                profile.PlayerName = "JugadorPrueba";
                profile.MemoryMb = 3072;
                premiumStore.SaveProfile(profile);

                var reloaded = new JavaProfileStore(
                    new JavaWorkspace(JavaWorkspaceKind.Premium, tempPremiumRoot));
                var persisted = reloaded.Find("1.20.1");
                if (persisted is { PlayerName: "JugadorPrueba", MemoryMb: 3072 } &&
                    noPremiumStore.Find("1.20.1") is null)
                    Pass("Perfiles guardados y aislados entre workspaces.");
                else
                {
                    Fail("El guardado de perfiles no quedó aislado o no persistió.");
                    failures++;
                }
            }
            finally
            {
                if (Directory.Exists(tempPremiumRoot))
                    Directory.Delete(tempPremiumRoot, true);
                if (Directory.Exists(tempNoPremiumRoot))
                    Directory.Delete(tempNoPremiumRoot, true);
            }

            Pass("Manifiesto oficial, Fabric y detección de Java ejecutados.");
        }
        catch (Exception ex)
        {
            Fail("Error en las comprobaciones de Minecraft Java: " + ex.Message);
            failures++;
        }

        Line(string.Empty);
        Line("[12] Interfaz XAML y pipeline de animaciones");
        try
        {
            var previousAnimations = AnimationHelper.AnimationsEnabled;
            AnimationHelper.AnimationsEnabled = true;

            _ = new SplashWindow();
            var loginViewModel = new LoginViewModel(new XdAuthService());
            _ = new LoginWindow(loginViewModel);

            var account = new XdAccount
            {
                UserId = "selftest",
                Email = "selftest@xdlauncher.invalid",
                DisplayName = "Auto Test",
                IdToken = "selftest",
                Provider = "password"
            };
            var shell = new ShellViewModel(
                new SettingsService(),
                new GameService(),
                new AuthService(),
                new AddonService(),
                new StoreCatalogService(),
                new SystemInfoService(),
                new DialogService(),
                new MinecraftDownloadService(),
                new UpdateService(),
                new UpdateCheckService("lferreyra-star/MinecraftLauncher", "0.0.0"),
                account);
            var main = new XdLauncher.MainWindow(shell);
            main.RunVisualSmokeTest();
            shell.Shutdown();

            AnimationHelper.AnimationsEnabled = previousAnimations;
            Pass("Splash, acceso, shell y transformaciones RenderTransform se cargan sin excepciones.");
        }
        catch (Exception ex)
        {
            Fail("Error cargando la interfaz o sus animaciones: " + ex.Message);
            failures++;
        }

        Line(string.Empty);
        Line("[13] Catálogo real de mods (Modrinth API)");
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(25));
            var modrinth = new ModrinthService();

            var versions = await modrinth.GetGameVersionsAsync(timeout.Token);
            var loaders = await modrinth.GetLoadersAsync(timeout.Token);
            Line($"  Versiones publicadas: {versions.Count} · loaders: {string.Join(", ", loaders)}");

            var page = await modrinth.SearchAsync("sodium", "1.20.1", "Fabric", null, "Popularidad", 0, 5, timeout.Token);
            if (page.Projects.Count > 0)
            {
                Line($"  Primero: {page.Projects[0].Name} · descargas {page.Projects[0].Downloads:N0}");
                var versionsForProject = await modrinth.GetVersionsAsync(page.Projects[0].Id, "1.20.1", "Fabric", timeout.Token);
                if (versionsForProject.Count > 0)
                    Pass($"Búsqueda real y resolución de versiones correctas ({page.Total} resultados, {versionsForProject.Count} versiones compatibles).");
                else
                    Fail("La API respondió pero no devolvió versiones compatibles para el primer resultado.");
            }
            else
            {
                Fail("La búsqueda real de Modrinth no devolvió resultados.");
                failures++;
            }
        }
        catch (Exception ex)
        {
            Fail("No se pudo consultar Modrinth: " + ex.Message);
            failures++;
        }

        Line(string.Empty);
        Line("[14] Instalación real de un mod desde Modrinth");
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromMinutes(2));
            var modrinth = new ModrinthService();
            var installer = new ModInstallService(modrinth);

            var page = await modrinth.SearchAsync("sodium", "1.20.1", "Fabric", null, "Popularidad", 0, 3, timeout.Token);
            var project = page.Projects.FirstOrDefault(p => string.Equals(p.Slug, "sodium", StringComparison.OrdinalIgnoreCase))
                          ?? page.Projects.FirstOrDefault();
            if (project is null)
                throw new InvalidOperationException("Modrinth no devolvió ningún proyecto para probar.");

            var tempRoot = Path.Combine(Path.GetTempPath(), "xd-modtest-" + Guid.NewGuid().ToString("N"));
            var workspace = new JavaWorkspace(JavaWorkspaceKind.NoPremium, tempRoot);
            var profile = new JavaProfile { VersionId = "1.20.1", ModLoader = JavaModLoaders.Fabric };
            workspace.EnsureProfileDirectories(profile);

            var result = await installer.InstallAsync(project, "1.20.1", "Fabric", workspace, profile,
                includeOptionalDependencies: false, null, timeout.Token);

            if (result.Installed.Count == 0)
                throw new InvalidOperationException("La instalación no registró ningún mod.");

            var installed = result.Installed[0];
            var installedPath = Path.Combine(workspace.GetModsDirectory(profile), installed.FileName);
            if (!File.Exists(installedPath) || new FileInfo(installedPath).Length <= 0)
                throw new InvalidOperationException("El archivo del mod no se instaló correctamente.");

            var library = installer.GetProfileLibrary(workspace, profile);
            if (library.Count == 0 || !string.Equals(library[0].ProjectId, installed.ProjectId, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("La biblioteca no conservó el mod instalado.");

            var installedSizeKb = new FileInfo(installedPath).Length / 1024;

            installer.SetEnabled(installed, workspace, false);
            if (!File.Exists(installedPath + ".disabled"))
                throw new InvalidOperationException("La desactivación no renombró el archivo.");
            installer.SetEnabled(installed, workspace, true);
            if (!File.Exists(installedPath))
                throw new InvalidOperationException("La reactivación no restauró el archivo.");

            try
            {
                await installer.InstallAsync(project, "1.12.2", "Forge", workspace, profile,
                    includeOptionalDependencies: false, null, timeout.Token);
                Fail("El instalador aceptó una combinación incompatible 1.12.2/Forge.");
                failures++;
            }
            catch (InvalidOperationException)
            {
                Pass("El instalador rechazó una combinación incompatible (1.12.2/Forge).");
            }

            installer.Remove(installed, workspace);
            if (File.Exists(installedPath) || installer.GetProfileLibrary(workspace, profile).Count != 0)
                throw new InvalidOperationException("La eliminación no limpió archivo y biblioteca.");

            Pass($"Instalación real verificada: {installed.Name} · {installedSizeKb} KB");

            try
            {
                if (Directory.Exists(tempRoot))
                    Directory.Delete(tempRoot, true);
            }
            catch
            {
                // El directorio temporal se limpiará en el próximo reinicio.
            }
        }
        catch (Exception ex)
        {
            Fail("Error en la instalación real del mod: " + ex.Message);
            failures++;
        }

        Line(string.Empty);
        Line("[15] Dependencias obligatorias reales");
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromMinutes(2));
            var modrinth = new ModrinthService();
            var installer = new ModInstallService(modrinth);
            var page = await modrinth.SearchAsync("iris", "1.20.1", "Fabric", null, "Popularidad", 0, 5, timeout.Token);
            var project = page.Projects.FirstOrDefault(p => string.Equals(p.Slug, "iris", StringComparison.OrdinalIgnoreCase))
                          ?? page.Projects.FirstOrDefault();
            if (project is null)
                throw new InvalidOperationException("No se encontró un proyecto con dependencias para probar.");

            var tempRoot = Path.Combine(Path.GetTempPath(), "xd-deptest-" + Guid.NewGuid().ToString("N"));
            var workspace = new JavaWorkspace(JavaWorkspaceKind.NoPremium, tempRoot);
            var profile = new JavaProfile { VersionId = "1.20.1", ModLoader = JavaModLoaders.Fabric };
            workspace.EnsureProfileDirectories(profile);

            var result = await installer.InstallAsync(project, "1.20.1", "Fabric", workspace, profile,
                includeOptionalDependencies: false, null, timeout.Token);

            var names = result.Installed.Select(item => item.Name).ToArray();
            if (!names.Any(n => string.Equals(n, project.Name, StringComparison.OrdinalIgnoreCase)) ||
                result.Installed.Count < 2)
                throw new InvalidOperationException("No se instalaron las dependencias obligatorias: " + string.Join(", ", names));

            Pass("Dependencias instaladas automáticamente: " + string.Join(" + ", names));
            try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true); } catch { }
        }
        catch (Exception ex)
        {
            Fail("Error probando dependencias reales: " + ex.Message);
            failures++;
        }

        Line(string.Empty);
        Line("[16] Descubrimiento real de modpacks");
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(25));
            var modrinth = new ModrinthService();
            var page = await modrinth.SearchAsync(string.Empty, null, null, null, "Popularidad", 0, 5,
                timeout.Token, projectType: "modpack");
            if (page.Projects.Count == 0)
                throw new InvalidOperationException("Modrinth no devolvió modpacks compatibles.");

            var first = page.Projects[0];
            var versions = await modrinth.GetVersionsAsync(first.Id, null, null, timeout.Token);
            if (!versions.Any(v => v.Files.Any(f => f.Url.EndsWith(".mrpack", StringComparison.OrdinalIgnoreCase))))
                throw new InvalidOperationException("El primer modpack no tiene archivos .mrpack.");

            Pass($"Modpacks reales: {page.Total}. Primero: {first.Name} · {versions.Count} versión(es).");
        }
        catch (Exception ex)
        {
            Fail("Error probando modpacks reales: " + ex.Message);
            failures++;
        }

        Line(string.Empty);
        Line("[17] Temas del centro de ajustes");
        try
        {
            ThemeManager.SetCustomAccent("#FF00FF");
            ThemeManager.Apply("Dark", "Personalizado");
            var brush = System.Windows.Application.Current?.Resources["AccentBrush"] as System.Windows.Media.SolidColorBrush;
            if (brush is null || brush.Color != System.Windows.Media.Colors.Magenta)
                throw new InvalidOperationException("El acento personalizado no se aplicó globalmente.");

            ThemeManager.Apply("Dark", "Verde");
            Pass("El tema personalizado cambia AccentBrush en toda la aplicación.");
        }
        catch (Exception ex)
        {
            Fail("Error probando temas: " + ex.Message);
            failures++;
        }

        Line(string.Empty);
        Line("[18] Sistema visual global");
        try
        {
            ThemeManager.Apply("Light", "Verde");
            var lightBg = System.Windows.Application.Current?.Resources["WindowBackgroundBrush"] as System.Windows.Media.SolidColorBrush;
            ThemeManager.Apply("Dark", "Verde");
            var darkBg = System.Windows.Application.Current?.Resources["WindowBackgroundBrush"] as System.Windows.Media.SolidColorBrush;

            if (lightBg is null || darkBg is null || lightBg.Color == darkBg.Color)
                throw new InvalidOperationException("El fondo global no cambia entre temas.");
            Pass("Temas claros/oscuros aplicados al sistema visual centralizado.");
        }
        catch (Exception ex)
        {
            Fail("Error probando el sistema visual global: " + ex.Message);
            failures++;
        }

        Line(string.Empty);
        Line("[19] Resolución real de instaladores Forge y OptiFine");
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            var service = new LoaderInstallerService();
            var catalog = LoaderInstallerService.CreateCatalog();
            var forgeItem = catalog.First(item => item.Key == "forge");
            var optiFineItem = catalog.First(item => item.Key == "optifine");

            var forge = await service.ResolveAsync(forgeItem, "1.20.1", timeout.Token);
            if (!forge.FileName.StartsWith("forge-1.20.1-", StringComparison.OrdinalIgnoreCase) ||
                !forge.FileName.EndsWith("-installer.jar", StringComparison.OrdinalIgnoreCase) ||
                !forge.DownloadUrl.StartsWith("https://maven.minecraftforge.net/", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Forge devolvió un instalador inesperado: " + forge.FileName);

            var optiFine = await service.ResolveAsync(optiFineItem, "1.20.1", timeout.Token);
            if (!optiFine.FileName.StartsWith("OptiFine_1.20.1_", StringComparison.OrdinalIgnoreCase) ||
                !optiFine.DownloadUrl.Contains("downloadx?f=", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("OptiFine devolvió un enlace inesperado: " + optiFine.FileName);

            Pass($"Instaladores resueltos: Forge {forge.VersionLabel} · OptiFine {optiFine.VersionLabel}.");
        }
        catch (Exception ex)
        {
            Fail("Error resolviendo instaladores reales: " + ex.Message);
            failures++;
        }

        Line(string.Empty);
        Line("[20] Comprobaciones deterministas sin red");
        try
        {
            if (!string.Equals(JavaModLoaders.Normalize("fOrGe"), JavaModLoaders.Forge, StringComparison.Ordinal) ||
                !string.Equals(JavaModLoaders.Normalize("desconocido"), JavaModLoaders.Vanilla, StringComparison.Ordinal))
                throw new InvalidOperationException("La normalización de loaders no es estable.");

            var diagnosticReport = DiagnosticService.BuildReport("prueba prueba@ejemplo.com C:\\Users\\EVIL\\Documents");
            if (diagnosticReport.Contains("prueba@ejemplo.com", StringComparison.OrdinalIgnoreCase) ||
                diagnosticReport.Contains("C:\\Users\\EVIL", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("El informe de diagnóstico expone datos personales.");

            var catalog = LoaderInstallerService.CreateCatalog();
            if (catalog.Count != 2 || catalog.Any(item =>
                    string.IsNullOrWhiteSpace(item.Name) || string.IsNullOrWhiteSpace(item.Website)))
                throw new InvalidOperationException("El catálogo de instaladores no es válido.");

            Pass("Loaders, saneamiento de diagnóstico y catálogo verificados sin depender de la red.");
        }
        catch (Exception ex)
        {
            Fail("Error en las comprobaciones deterministas: " + ex.Message);
            failures++;
        }

        Line(string.Empty);
        Line("[21] Identidad de versiones Forge");
        try
        {
            var derived = JavaService.ForgeVersionId("1.20.1", "47.4.28");
            if (!string.Equals(derived, "1.20.1-forge-47.4.28", StringComparison.Ordinal))
                throw new InvalidOperationException("La versión derivada de Forge no sigue el formato oficial: " + derived);
            if (!string.Equals(JavaService.ForgeVersionId("1.20.1", string.Empty), "1.20.1", StringComparison.Ordinal))
                throw new InvalidOperationException("Una versión sin cargador no debe derivarse.");
            Pass("Versión derivada de Forge coherente con el instalador oficial.");
        }
        catch (Exception ex)
        {
            Fail("Error en la identidad de versiones Forge: " + ex.Message);
            failures++;
        }

        Line(string.Empty);
        Line("[22] Identidad de versiones NeoForge y Quilt");
        try
        {
            if (!string.Equals(JavaService.NeoForgeVersionId("1.20.4", "20.4.253"),
                    "neoforge-20.4.253", StringComparison.Ordinal))
                throw new InvalidOperationException("La versión derivada de NeoForge no es coherente.");
            if (!string.Equals(JavaService.QuiltVersionId("1.20.4"), "1.20.4-quilt", StringComparison.Ordinal))
                throw new InvalidOperationException("La versión derivada de Quilt no es coherente.");
            Pass("Versiones derivadas de NeoForge y Quilt coherentes.");
        }
        catch (Exception ex)
        {
            Fail("Error en la identidad de versiones NeoForge/Quilt: " + ex.Message);
            failures++;
        }

        Line(string.Empty);
        Line("[23] Argumentos JVM por perfil");
        try
        {
            var parsed = JavaService.ParseJvmArguments("-Xmx2G -Dfoo=\"bar baz\" -Dsimple=1");
            if (parsed.Count != 3 || parsed[1] != "-Dfoo=bar baz" || parsed[2] != "-Dsimple=1")
                throw new InvalidOperationException("El análisis de argumentos JVM no respeta las comillas.");
            Pass("Argumentos JVM con valores entre comillas analizados correctamente.");
        }
        catch (Exception ex)
        {
            Fail("Error analizando argumentos JVM: " + ex.Message);
            failures++;
        }

        Line(string.Empty);
        Line("[24] Persistencia de argumentos JVM por perfil");
        var jvmTemp = Path.Combine(Paths.CacheDirectory, "jvm-profile-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new JavaProfileStore(new JavaWorkspace(JavaWorkspaceKind.NoPremium, jvmTemp));
            var profile = store.GetOrCreate("1.20.1");
            profile.JvmArguments = "-Xmx2G -Dfoo=bar";
            store.SaveProfile(profile);

            var reloaded = new JavaProfileStore(new JavaWorkspace(JavaWorkspaceKind.NoPremium, jvmTemp));
            if (!string.Equals(reloaded.Find("1.20.1")?.JvmArguments, "-Xmx2G -Dfoo=bar", StringComparison.Ordinal))
                throw new InvalidOperationException("Los argumentos JVM no sobrevivieron al guardado del perfil.");
            Pass("Argumentos JVM persistidos por perfil en workspace aislado.");
        }
        catch (Exception ex)
        {
            Fail("Error persistiendo argumentos JVM: " + ex.Message);
            failures++;
        }
        finally
        {
            try { if (Directory.Exists(jvmTemp)) Directory.Delete(jvmTemp, true); } catch { }
        }

        Line(string.Empty);
        Line("[25] Recursos Java y copias de seguridad");
        var resourceTemp = Path.Combine(Paths.CacheDirectory, "resources-" + Guid.NewGuid().ToString("N"));
        try
        {
            var workspace = new JavaWorkspace(JavaWorkspaceKind.NoPremium, resourceTemp);
            workspace.EnsureDirectories();
            var profile = new JavaProfile { VersionId = "1.20.1" };
            workspace.EnsureProfileDirectories(profile);
            var gameDirectory = workspace.GetGameDirectory(profile);

            var packDirectory = Path.Combine(gameDirectory, "resourcepacks");
            Directory.CreateDirectory(packDirectory);
            File.WriteAllText(Path.Combine(packDirectory, "pack.zip"), "contenido de prueba");

            var worldDirectory = Path.Combine(gameDirectory, "saves", "Mundo prueba");
            var dataPacks = Path.Combine(worldDirectory, "datapacks");
            Directory.CreateDirectory(dataPacks);
            File.WriteAllText(Path.Combine(worldDirectory, "level.dat"), "datos");
            File.WriteAllText(Path.Combine(dataPacks, "pack.zip"), "datapack");

            var service = new JavaResourceService();
            var resources = service.List(workspace, profile);
            if (!resources.Any(item => item.Kind == JavaResourceService.ResourcePack) ||
                !resources.Any(item => item.Kind == JavaResourceService.World) ||
                !resources.Any(item => item.Kind == JavaResourceService.DataPack))
                throw new InvalidOperationException("El inventario de recursos no detectó todos los tipos.");

            var world = resources.First(item => item.Kind == JavaResourceService.World);
            var backup = service.BackupWorld(workspace, profile, world);
            if (!File.Exists(backup) || new FileInfo(backup).Length == 0)
                throw new InvalidOperationException("La copia de seguridad del mundo no se creó.");

            service.RestoreWorldBackup(workspace, profile, backup, "Mundo restaurado");
            if (!File.Exists(Path.Combine(gameDirectory, "saves", "Mundo restaurado", "level.dat")))
                throw new InvalidOperationException("La restauración no recuperó el mundo.");

            Pass("Recursos listados, mundo copiado y restaurado en workspace aislado.");
        }
        catch (Exception ex)
        {
            Fail("Error probando recursos Java: " + ex.Message);
            failures++;
        }
        finally
        {
            try { if (Directory.Exists(resourceTemp)) Directory.Delete(resourceTemp, true); } catch { }
        }

        Line(string.Empty);
        Line("[26] Mundos Bedrock y copias de seguridad");
        var bedrockTemp = Path.Combine(Paths.CacheDirectory, "bedrock-worlds-" + Guid.NewGuid().ToString("N"));
        try
        {
            var worlds = Path.Combine(bedrockTemp, "minecraftWorlds");
            var backups = Path.Combine(bedrockTemp, "backups");
            var world = Path.Combine(worlds, "Mundo Bedrock");
            Directory.CreateDirectory(world);
            File.WriteAllText(Path.Combine(world, "level.dat"), "datos");
            File.WriteAllText(Path.Combine(world, "levelname.txt"), "Mi mundo");

            var service = new BedrockWorldService();
            var detected = service.List(worlds);
            if (detected.Count != 1 || detected[0].Name != "Mi mundo")
                throw new InvalidOperationException("No se detectó el mundo Bedrock por su levelname.txt.");

            var backup = service.Backup(worlds, backups, detected[0]);
            if (!File.Exists(backup))
                throw new InvalidOperationException("No se creó la copia del mundo Bedrock.");

            service.Restore(worlds, backups, backup, "Mundo restaurado");
            if (!File.Exists(Path.Combine(worlds, "Mundo restaurado", "level.dat")))
                throw new InvalidOperationException("No se restauró el mundo Bedrock.");

            Pass("Mundos Bedrock listados, respaldados y restaurados en directorio temporal.");
        }
        catch (Exception ex)
        {
            Fail("Error probando mundos Bedrock: " + ex.Message);
            failures++;
        }
        finally
        {
            try { if (Directory.Exists(bedrockTemp)) Directory.Delete(bedrockTemp, true); } catch { }
        }

        Line(string.Empty);
        Line("[27] Activación y desactivación de complementos");
        var addonTemp = Path.Combine(Paths.CacheDirectory, "addon-toggle-" + Guid.NewGuid().ToString("N"));
        try
        {
            var installedRoot = Path.Combine(addonTemp, "com.mojang");
            var disabledRoot = Path.Combine(addonTemp, "disabled");
            var pack = Path.Combine(installedRoot, "resource_packs", "pack de prueba");
            Directory.CreateDirectory(pack);
            File.WriteAllText(Path.Combine(pack, "manifest.json"), "{}");

            var service = new AddonService();
            var installed = new AddonItem
            {
                Key = "pack",
                Name = "Pack de prueba",
                Category = AddonCategory.ResourcePack,
                IsInstalled = true,
                FolderPath = pack
            };

            service.SetEnabled(installed, false, "Retail", installedRoot, disabledRoot);
            var disabledPath = Path.Combine(disabledRoot, "pack de prueba");
            if (Directory.Exists(pack) || !Directory.Exists(disabledPath))
                throw new InvalidOperationException("El complemento no se movió a desactivados.");

            var disabled = new AddonItem
            {
                Key = "pack",
                Name = "Pack de prueba",
                Category = AddonCategory.ResourcePack,
                FolderPath = disabledPath,
                SourceFile = disabledPath
            };
            service.SetEnabled(disabled, true, "Retail", installedRoot, disabledRoot);
            if (!Directory.Exists(pack) || Directory.Exists(disabledPath))
                throw new InvalidOperationException("El complemento no se reactivó.");

            Pass("Complemento desactivado y reactivado sin borrar archivos.");
        }
        catch (Exception ex)
        {
            Fail("Error probando activación de complementos: " + ex.Message);
            failures++;
        }
        finally
        {
            try { if (Directory.Exists(addonTemp)) Directory.Delete(addonTemp, true); } catch { }
        }

        Line(string.Empty);
        Line("[28] Argumentos ADB para transferencia de archivos");
        try
        {
            var quoted = AdbService.QuoteArgument("C:\\Mis archivos\\mapa.mcworld");
            if (!quoted.StartsWith('"') || !quoted.EndsWith('"') || !quoted.Contains("Mis archivos"))
                throw new InvalidOperationException("La ruta con espacios no se preservó al citar el argumento.");
            var injected = AdbService.QuoteArgument("a\" b");
            if (!injected.Contains("\\\""))
                throw new InvalidOperationException("Las comillas del argumento no se escaparon.");
            Pass("Rutas con espacios y comillas citadas de forma segura para ADB.");
        }
        catch (Exception ex)
        {
            Fail("Error citando argumentos ADB: " + ex.Message);
            failures++;
        }

        Line(string.Empty);
        Line("[29] Progreso, velocidad y pausa de descargas");
        try
        {
            var item = new DownloadItem
            {
                Key = "prueba",
                Title = "Descarga de prueba",
                Description = "Prueba determinista del gestor de descargas.",
                DownloadUrl = "https://example.invalid/file",
                StoreUrl = string.Empty,
                FileName = "file.bin",
                Category = "Herramientas",
                IconGlyph = "\uE896"
            };
            item.UpdateProgress(100_000, 1_000_000);
            await Task.Delay(80, cancellationToken);
            item.UpdateProgress(200_000, 1_000_000);
            if (item.BytesPerSecond <= 0 || item.Eta is null)
                throw new InvalidOperationException("No se calculó velocidad y tiempo estimado.");
            if (!item.CanPause)
                throw new InvalidOperationException("La descarga activa no se puede pausar.");
            item.MarkPaused();
            if (!item.CanResume || item.StateLabel != "Pausado")
                throw new InvalidOperationException("La descarga pausada no se puede reanudar.");
            item.Reset();
            if (item.BytesPerSecond != 0 || item.Eta is not null || item.State != DownloadState.Idle)
                throw new InvalidOperationException("Reiniciar no limpió el estado de la descarga.");
            Pass("Velocidad, ETA, pausa y reanudación verificadas.");
        }
        catch (Exception ex)
        {
            Fail("Error probando descargas: " + ex.Message);
            failures++;
        }

        Line(string.Empty);
        Line("[30] Redacción de credenciales en registros");
        try
        {
            var sample = "Bearer eyJhbGciOi.token.firma id_token=abc123 refresh_token=xyz auth_session=sesion";
            var scrubbed = LogService.Scrub(sample);
            if (scrubbed.Contains("abc123") || scrubbed.Contains("xyz") ||
                scrubbed.Contains("sesion") || scrubbed.Contains("token.firma"))
                throw new InvalidOperationException("Una credencial no fue redactada en el registro.");
            Pass("Tokens JWT, Bearer y parámetros de sesión redactados en los logs.");
        }
        catch (Exception ex)
        {
            Fail("Error redactando credenciales: " + ex.Message);
            failures++;
        }

        Line(string.Empty);
        Line("[31] Diagnóstico de runtimes Java");
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            var java = new JavaService(Paths.CreateNoPremiumJavaWorkspace());
            var diagnostics = await java.DescribeJavaAsync(8, null, timeout.Token);
            if (string.IsNullOrWhiteSpace(diagnostics.Summary))
                throw new InvalidOperationException("El diagnóstico no devolvió un resumen.");
            if (diagnostics.Candidates.Any(candidate => candidate.Status is not
                ("compatible" or "incompatible" or "descartado" or "ilegible")))
                throw new InvalidOperationException("Hay candidatos con estado desconocido.");
            Line($"  {diagnostics.Summary}");
            Line($"  Candidatos examinados: {diagnostics.Candidates.Count}.");
            Pass("Diagnóstico Java real y determinista.");
        }
        catch (Exception ex)
        {
            Fail("Error diagnosticando Java: " + ex.Message);
            failures++;
        }

        Line(string.Empty);
        Line("========================================");
        Line(failures == 0
            ? "RESULTADO: correcto (las funciones que requieren Minecraft se omiten si no está instalado)."
            : $"RESULTADO: {failures} comprobación(es) con problemas.");
        Line($"Registro: {LogService.CurrentFile ?? Paths.LogsDirectory}");

        var report = _output.ToString();
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "selftest-report.txt");
            await File.WriteAllTextAsync(path, report, cancellationToken);
            Line($"Informe guardado en: {path}");
        }
        catch
        {
            // Console output is still available.
        }

        Console.WriteLine(report);
        return failures == 0 ? 0 : 2;
    }

    /// <summary>Prueba de integración aislada: instala Forge en un workspace temporal.</summary>
    public async Task<int> RunForgeInstallIntegrationAsync(CancellationToken cancellationToken = default)
    {
        Console.WriteLine("XD Launcher · instalación aislada de Forge");
        Console.WriteLine("==========================================");
        var tempRoot = Path.Combine(Paths.CacheDirectory,
            "forge-integration-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromMinutes(12));

            var workspace = new JavaWorkspace(JavaWorkspaceKind.NoPremium, tempRoot);
            workspace.EnsureDirectories();
            var java = new JavaService(workspace);

            Console.WriteLine("Instalando Minecraft 1.16.5 en workspace temporal…");
            await java.InstallAsync("1.16.5", null, timeout.Token);

            Console.WriteLine("Ejecutando instalador oficial de Forge…");
            var loaderVersion = await java.InstallForgeAsync("1.16.5", null, null, timeout.Token);
            var derivedId = JavaService.ForgeVersionId("1.16.5", loaderVersion);
            if (!java.IsInstalled(derivedId))
                throw new InvalidOperationException("No se creó la versión derivada " + derivedId + ".");

            var derivedPath = Path.Combine(workspace.VersionsDirectory, derivedId, derivedId + ".json");
            var basePath = Path.Combine(workspace.VersionsDirectory, "1.16.5", "1.16.5.json");
            using var derivedJson = JsonDocument.Parse(File.ReadAllText(derivedPath));
            using var baseJson = JsonDocument.Parse(File.ReadAllText(basePath));
            var derivedLibraries = derivedJson.RootElement.GetProperty("libraries").GetArrayLength();
            var baseLibraries = baseJson.RootElement.GetProperty("libraries").GetArrayLength();
            if (derivedLibraries < baseLibraries)
                throw new InvalidOperationException("La versión derivada perdió bibliotecas de la versión base.");
            var gameArguments = derivedJson.RootElement.GetProperty("arguments").GetProperty("game");
            if (!gameArguments.EnumerateArray().Any(item => item.GetString() == "--username"))
                throw new InvalidOperationException("La versión derivada no conservó los argumentos del juego base.");

            Console.WriteLine($"[OK] Forge {loaderVersion} instalado como {derivedId} · bibliotecas {derivedLibraries} · argumentos heredados.");
            return 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine("[ERROR] " + ex.Message);
            LogService.Error(ex, "Falló la prueba de integración de Forge.");
            return 2;
        }
        finally
        {
            try
            {
                if (Directory.Exists(tempRoot))
                    Directory.Delete(tempRoot, true);
            }
            catch
            {
                Console.WriteLine("El directorio temporal se limpiará en el próximo inicio.");
            }
        }
    }

    /// <summary>Prueba de integración aislada: NeoForge y Quilt sobre una misma versión vanilla.</summary>
    public async Task<int> RunOtherLoadersIntegrationAsync(CancellationToken cancellationToken = default)
    {
        Console.WriteLine("XD Launcher · integración aislada de NeoForge y Quilt");
        Console.WriteLine("====================================================");
        var tempRoot = Path.Combine(Paths.CacheDirectory,
            "loaders-integration-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromMinutes(15));

            var workspace = new JavaWorkspace(JavaWorkspaceKind.NoPremium, tempRoot);
            workspace.EnsureDirectories();
            var java = new JavaService(workspace);

            Console.WriteLine("Instalando Minecraft 1.20.4 en workspace temporal…");
            await java.InstallAsync("1.20.4", null, timeout.Token);

            Console.WriteLine("Ejecutando instalador oficial de NeoForge…");
            var neoVersion = await java.InstallNeoForgeAsync("1.20.4", null, null, timeout.Token);
            var neoId = JavaService.NeoForgeVersionId("1.20.4", neoVersion);
            if (!java.IsInstalled(neoId))
                throw new InvalidOperationException("No se creó la versión derivada " + neoId + ".");
            Console.WriteLine($"[OK] NeoForge {neoVersion} instalado como {neoId}.");

            Console.WriteLine("Fusionando perfil oficial de Quilt…");
            var quiltVersion = await java.InstallQuiltAsync("1.20.4", null, timeout.Token);
            var quiltId = JavaService.QuiltVersionId("1.20.4");
            if (!java.IsInstalled(quiltId))
                throw new InvalidOperationException("No se creó la versión derivada " + quiltId + ".");
            Console.WriteLine($"[OK] Quilt {quiltVersion} instalado como {quiltId}.");
            return 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine("[ERROR] " + ex.Message);
            LogService.Error(ex, "Falló la prueba de integración de NeoForge/Quilt.");
            return 2;
        }
        finally
        {
            try
            {
                if (Directory.Exists(tempRoot))
                    Directory.Delete(tempRoot, true);
            }
            catch
            {
                Console.WriteLine("El directorio temporal se limpiará en el próximo inicio.");
            }
        }
    }

    /// <summary>Inicia realmente Minecraft Java en un workspace aislado y termina el proceso.</summary>
    public async Task<int> RunJavaLaunchIntegrationAsync(CancellationToken cancellationToken = default)
    {
        Console.WriteLine("XD Launcher · prueba real de lanzamiento Java");
        Console.WriteLine("===========================================");
        var tempRoot = Path.Combine(Paths.CacheDirectory,
            "java-launch-integration-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromMinutes(5));

            var workspace = new JavaWorkspace(JavaWorkspaceKind.NoPremium, tempRoot);
            workspace.EnsureDirectories();
            var store = new JavaProfileStore(workspace);
            var versionId = store.Config.LastVersionId;
            if (string.IsNullOrWhiteSpace(versionId))
                versionId = "1.16.5";

            var source = new JavaService(Paths.CreateNoPremiumJavaWorkspace());
            if (!source.IsInstalled(versionId))
            {
                Console.WriteLine($"[ERROR] No hay una versión instalada para probar ({versionId}).");
                return 2;
            }

            Directory.CreateDirectory(Path.Combine(tempRoot, "game"));
            var java = source;
            var session = new JavaSession
            {
                IsPremium = false,
                PlayerName = "XdDiag",
                Uuid = JavaService.OfflineUuid("XdDiag"),
                AccessToken = "0",
                Notice = "Prueba aislada sin cuenta Microsoft."
            };
            var result = await java.LaunchAsync(versionId, session, 1024, null, null, timeout.Token,
                Path.Combine(tempRoot, "game"), string.Empty);
            if (!result.Success)
            {
                Console.WriteLine("[ERROR] " + result.Message);
                return 2;
            }

            await Task.Delay(TimeSpan.FromSeconds(6), timeout.Token);
            if (!java.IsRunning(versionId))
            {
                Console.WriteLine("[ERROR] El proceso del juego terminó antes de verificarse.");
                return 2;
            }

            Console.WriteLine($"[OK] Proceso del juego iniciado (PID {result.ProcessId}) y verificado.");
            java.Kill(versionId);
            Console.WriteLine("[OK] Proceso de prueba detenido.");
            return 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine("[ERROR] " + ex.Message);
            LogService.Error(ex, "Falló la prueba real de lanzamiento Java.");
            return 2;
        }
        finally
        {
            try
            {
                if (Directory.Exists(tempRoot))
                    Directory.Delete(tempRoot, true);
            }
            catch
            {
                Console.WriteLine("El directorio temporal se limpiará en el próximo inicio.");
            }
        }
    }

    private static bool IsElevated()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    private void Line(string text) => _output.AppendLine(text);
    private void Pass(string text) => Line("  [OK] " + text);
    private void Fail(string text) => Line("  [ERROR] " + text);
}
