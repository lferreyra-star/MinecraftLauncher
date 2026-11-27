using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using XdLauncher.Core;

namespace XdLauncher.Services;

public sealed class LoaderInstallerItem : ObservableObject
{
    private bool _isInstalled;
    private string _installedFileName = string.Empty;
    private string _resolvedVersion = string.Empty;

    public required string Key { get; init; }
    public required string Name { get; init; }
    public required string Description { get; init; }
    public required string Website { get; init; }
    public required string IconGlyph { get; init; }
    public required string Badge { get; init; }
    public required string Note { get; init; }
    public required string FilePrefix { get; init; }
    public string FileExtension { get; init; } = ".jar";

    public bool IsInstalled
    {
        get => _isInstalled;
        set
        {
            if (!SetProperty(ref _isInstalled, value))
                return;
            OnPropertyChanged(nameof(StateLabel));
            OnPropertyChanged(nameof(ActionLabel));
        }
    }

    public string InstalledFileName
    {
        get => _installedFileName;
        set => SetProperty(ref _installedFileName, value);
    }

    public string ResolvedVersion
    {
        get => _resolvedVersion;
        set => SetProperty(ref _resolvedVersion, value);
    }

    public string StateLabel => IsInstalled ? "INSTALADO" : "DISPONIBLE";
    public string ActionLabel => IsInstalled ? "REINSTALAR" : "INSTALAR";
}

public sealed record LoaderInstallerResolution(string VersionLabel, string FileName, string DownloadUrl);

/// <summary>
/// Resuelve y descarga los instaladores oficiales de Forge y OptiFine para la versión
/// Java seleccionada, usando únicamente los catálogos publicados por sus proyectos.
/// </summary>
public sealed class LoaderInstallerService
{
    private const string ForgePromotionsUrl = "https://files.minecraftforge.net/net/minecraftforge/forge/promotions_slim.json";
    private const string ForgeMavenRoot = "https://maven.minecraftforge.net/net/minecraftforge/forge/";
    private const string NeoForgeMetadataUrl = "https://maven.neoforged.net/releases/net/neoforged/neoforge/maven-metadata.xml";
    private const string NeoForgeMavenRoot = "https://maven.neoforged.net/releases/net/neoforged/neoforge/";
    private const string QuiltMetaRoot = "https://meta.quiltmc.org/v3/versions/loader/";
    private const string OptiFineDownloadsUrl = "https://optifine.net/downloads";
    private const string OptiFineRoot = "https://optifine.net/";

    private static readonly HttpClient Client = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(45) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (XDLauncher)");
        return client;
    }

    public static IReadOnlyList<LoaderInstallerItem> CreateCatalog() =>
    [
        new LoaderInstallerItem
        {
            Key = "forge",
            Name = "Forge",
            Description = "Cargador de mods más usado para Minecraft Java. Descarga el instalador oficial recomendado para tu versión.",
            Website = "https://files.minecraftforge.net/",
            IconGlyph = "\uE7B8",
            Badge = "FORGE",
            Note = "El instalador se guarda en mods. Para activar Forge usa «INSTALAR CARGADOR» en la pestaña Java.",
            FilePrefix = "forge-"
        },
        new LoaderInstallerItem
        {
            Key = "optifine",
            Name = "OptiFine",
            Description = "Optimización y shaders. Descarga el JAR oficial compatible con tu versión directamente desde optifine.net.",
            Website = "https://optifine.net/downloads",
            IconGlyph = "\uE7B8",
            Badge = "OPTIFINE",
            Note = "Requiere Forge en versiones modernas. El JAR se guarda en la carpeta mods del perfil.",
            FilePrefix = "OptiFine_"
        }
    ];

    public void RefreshInstalled(IEnumerable<LoaderInstallerItem> items, string modsDirectory)
    {
        foreach (var item in items)
        {
            item.IsInstalled = false;
            item.InstalledFileName = string.Empty;
        }

        if (!Directory.Exists(modsDirectory))
            return;

        foreach (var file in Directory.EnumerateFiles(modsDirectory, "*.jar"))
        {
            var name = Path.GetFileName(file);
            var item = items.FirstOrDefault(candidate =>
                name.StartsWith(candidate.FilePrefix, StringComparison.OrdinalIgnoreCase));
            if (item is null)
                continue;

            item.IsInstalled = true;
            item.InstalledFileName = name;
        }
    }

    public async Task<LoaderInstallerResolution> ResolveAsync(
        LoaderInstallerItem item, string gameVersion, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(gameVersion))
            throw new InvalidOperationException("Selecciona una versión de Minecraft Java antes de instalar.");

        return item.Key switch
        {
            "forge" => await ResolveForgeAsync(gameVersion, cancellationToken),
            "optifine" => await ResolveOptiFineAsync(gameVersion, cancellationToken),
            _ => throw new InvalidOperationException($"Instalador desconocido: {item.Name}.")
        };
    }

    public async Task<LoaderInstallerResolution> InstallAsync(
        LoaderInstallerItem item,
        string gameVersion,
        string modsDirectory,
        IProgress<DownloadProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var resolution = await ResolveAsync(item, gameVersion, cancellationToken);
        Directory.CreateDirectory(modsDirectory);
        var destination = Path.Combine(modsDirectory, resolution.FileName);

        await DownloadService.DownloadAsync(resolution.DownloadUrl, destination, progress, cancellationToken);
        ValidateJar(destination);
        return resolution;
    }

    private static void ValidateJar(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            var buffer = new byte[2];
            var read = stream.Read(buffer, 0, buffer.Length);
            if (read < 2 || buffer[0] != (byte)'P' || buffer[1] != (byte)'K')
                throw new InvalidOperationException("La descarga no es un archivo JAR válido.");
            if (stream.Length < 4096)
                throw new InvalidOperationException("El archivo descargado está incompleto.");
        }
        catch
        {
            if (File.Exists(path))
                File.Delete(path);
            throw;
        }
    }

    public async Task<LoaderInstallerResolution> ResolveForgeAsync(
        string gameVersion, CancellationToken cancellationToken = default)
    {
        var json = await Client.GetStringAsync(ForgePromotionsUrl, cancellationToken);
        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("promos", out var promos))
            throw new InvalidOperationException("El catálogo de Forge no tiene la estructura esperada.");

        string? loaderVersion = null;
        foreach (var suffix in new[] { "recommended", "latest" })
        {
            if (promos.TryGetProperty($"{gameVersion}-{suffix}", out var value))
            {
                loaderVersion = value.GetString();
                if (!string.IsNullOrWhiteSpace(loaderVersion))
                    break;
            }
        }

        if (string.IsNullOrWhiteSpace(loaderVersion))
            throw new InvalidOperationException($"Forge no publica una versión estable para Minecraft {gameVersion}.");

        var fullVersion = $"{gameVersion}-{loaderVersion}";
        var fileName = $"forge-{fullVersion}-installer.jar";
        return new LoaderInstallerResolution(
            loaderVersion,
            fileName,
            $"{ForgeMavenRoot}{fullVersion}/{fileName}");
    }

    public async Task<LoaderInstallerResolution> ResolveNeoForgeAsync(
        string gameVersion, CancellationToken cancellationToken = default)
    {
        var prefix = NeoForgePrefix(gameVersion);
        if (prefix is null)
            throw new InvalidOperationException($"No se puede derivar una versión de NeoForge para Minecraft {gameVersion}.");

        var metadata = await Client.GetStringAsync(NeoForgeMetadataUrl, cancellationToken);
        var candidates = Regex.Matches(metadata, @"<version>([^<]+)</version>")
            .Select(match => match.Groups[1].Value)
            .Where(value => value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
                            Regex.IsMatch(value, "^[0-9.]+$"))
            .Select(value => (Text: value, Parsed: Version.TryParse(value, out var parsed)
                ? parsed : new Version(0, 0)))
            .OrderByDescending(item => item.Parsed)
            .Select(item => item.Text)
            .ToList();

        var loaderVersion = candidates.FirstOrDefault();
        if (loaderVersion is null)
            throw new InvalidOperationException($"NeoForge no publica una versión para Minecraft {gameVersion}.");

        return new LoaderInstallerResolution(
            loaderVersion,
            $"neoforge-{loaderVersion}-installer.jar",
            $"{NeoForgeMavenRoot}{loaderVersion}/neoforge-{loaderVersion}-installer.jar");
    }

    private static string? NeoForgePrefix(string gameVersion)
    {
        if (string.IsNullOrWhiteSpace(gameVersion))
            return null;
        var parts = gameVersion.Split('.');
        if (gameVersion.StartsWith("1.", StringComparison.Ordinal))
            return parts.Length >= 3 ? $"{parts[1]}.{parts[2]}." : $"{parts[1]}.0.";
        return parts.Length >= 3 ? $"{parts[0]}.{parts[1]}.{parts[2]}." : gameVersion + ".";
    }

    public async Task<LoaderInstallerResolution> ResolveQuiltAsync(
        string gameVersion, CancellationToken cancellationToken = default)
    {
        var listJson = await Client.GetStringAsync(QuiltMetaRoot + gameVersion, cancellationToken);
        var entries = JsonNode.Parse(listJson)?.AsArray();
        if (entries is null || entries.Count == 0)
            throw new InvalidOperationException($"Quilt no publica un cargador para Minecraft {gameVersion}.");

        string? loaderVersion = null;
        foreach (var entry in entries)
        {
            var candidate = (entry?["loader"] as System.Text.Json.Nodes.JsonObject)?["version"]?.GetValue<string>();
            if (!string.IsNullOrWhiteSpace(candidate))
            {
                loaderVersion = candidate;
                break;
            }
        }
        if (string.IsNullOrWhiteSpace(loaderVersion))
            throw new InvalidOperationException("El catálogo de Quilt no indicó una versión de cargador.");

        return new LoaderInstallerResolution(
            loaderVersion!,
            $"quilt-loader-{loaderVersion}.jar",
            $"{QuiltMetaRoot}{gameVersion}/{loaderVersion}/profile/json");
    }

    private static async Task<LoaderInstallerResolution> ResolveOptiFineAsync(
        string gameVersion, CancellationToken cancellationToken)
    {
        var page = await Client.GetStringAsync(OptiFineDownloadsUrl, cancellationToken);
        var pattern = $@"adloadx\?f=(OptiFine_{Regex.Escape(gameVersion)}_[^""&<>\s]+\.jar)";
        var matches = Regex.Matches(page, pattern, RegexOptions.IgnoreCase);
        var fileName = matches
            .Select(match => match.Groups[1].Value)
            .FirstOrDefault(name => !name.StartsWith("preview_", StringComparison.OrdinalIgnoreCase));

        if (string.IsNullOrWhiteSpace(fileName))
            throw new InvalidOperationException($"OptiFine no publica una versión para Minecraft {gameVersion}.");

        var details = await Client.GetStringAsync(OptiFineRoot + "adloadx?f=" + fileName, cancellationToken);
        var linkMatch = Regex.Match(details, @"downloadx\?f=[^'""\s]+", RegexOptions.IgnoreCase);
        if (!linkMatch.Success)
            throw new InvalidOperationException("No se pudo obtener el enlace de descarga de OptiFine.");

        var label = fileName
            .Replace("OptiFine_" + gameVersion + "_", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace(".jar", string.Empty, StringComparison.OrdinalIgnoreCase);

        return new LoaderInstallerResolution(label, fileName, OptiFineRoot + linkMatch.Value);
    }
}
