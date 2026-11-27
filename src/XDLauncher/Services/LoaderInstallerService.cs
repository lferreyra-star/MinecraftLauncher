using System.Net.Http;
using System.Text.Json;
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
            Note = "El instalador se guarda en mods. Para activar Forge hay que ejecutarlo una vez desde esa carpeta.",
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
