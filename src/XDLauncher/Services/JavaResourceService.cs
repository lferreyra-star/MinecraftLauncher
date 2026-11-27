using System.IO.Compression;
using XdLauncher.Models;

namespace XdLauncher.Services;

public sealed record JavaResourceEntry(
    string Name,
    string FullPath,
    string Kind,
    long SizeBytes,
    DateTimeOffset Modified)
{
    public string SizeLabel => SizeBytes >= 1024 * 1024
        ? $"{SizeBytes / 1024d / 1024d:0.#} MB"
        : $"{Math.Max(1, SizeBytes / 1024):0} KB";
}

/// <summary>
/// Gestiona los recursos reales de un perfil Java: resource packs, shaders, datapacks,
/// mundos y copias de seguridad. Todas las rutas quedan dentro del workspace aislado.
/// </summary>
public sealed class JavaResourceService
{
    public const string ResourcePack = "Resource pack";
    public const string Shader = "Shader";
    public const string DataPack = "Datapack";
    public const string World = "Mundo";

    private static readonly string[] PackFolders = ["resourcepacks", "shaders"];

    public IReadOnlyList<JavaResourceEntry> List(JavaWorkspace workspace, JavaProfile profile)
    {
        var result = new List<JavaResourceEntry>();
        var gameDirectory = workspace.GetGameDirectory(profile);

        foreach (var folder in PackFolders)
        {
            var kind = folder == "shaders" ? Shader : ResourcePack;
            var directory = Path.Combine(gameDirectory, folder);
            if (!Directory.Exists(directory))
                continue;

            foreach (var path in Directory.EnumerateFileSystemEntries(directory))
            {
                var info = new FileInfo(path);
                var isDirectory = Directory.Exists(path);
                if (!isDirectory && !path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                    continue;
                result.Add(new JavaResourceEntry(Path.GetFileName(path), path, kind,
                    isDirectory ? DirectorySize(path) : info.Length,
                    isDirectory ? Directory.GetLastWriteTimeUtc(path) : File.GetLastWriteTimeUtc(path)));
            }
        }

        var savesDirectory = Path.Combine(gameDirectory, "saves");
        if (Directory.Exists(savesDirectory))
        {
            foreach (var worldPath in Directory.EnumerateDirectories(savesDirectory)
                         .Where(path => File.Exists(Path.Combine(path, "level.dat"))))
            {
                result.Add(new JavaResourceEntry(Path.GetFileName(worldPath), worldPath, World,
                    DirectorySize(worldPath), Directory.GetLastWriteTimeUtc(worldPath)));
                var dataPacks = Path.Combine(worldPath, "datapacks");
                if (!Directory.Exists(dataPacks))
                    continue;
                foreach (var pack in Directory.EnumerateFileSystemEntries(dataPacks))
                {
                    var isDirectory = Directory.Exists(pack);
                    if (!isDirectory && !pack.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                        continue;
                    result.Add(new JavaResourceEntry(Path.GetFileName(pack), pack, DataPack,
                        isDirectory ? DirectorySize(pack) : new FileInfo(pack).Length,
                        isDirectory ? Directory.GetLastWriteTimeUtc(pack) : File.GetLastWriteTimeUtc(pack)));
                }
            }
        }

        return result.OrderBy(item => item.Kind, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public string BackupWorld(JavaWorkspace workspace, JavaProfile profile, JavaResourceEntry world)
    {
        if (world.Kind != World || !Directory.Exists(world.FullPath))
            throw new InvalidOperationException("El mundo seleccionado ya no existe.");

        var backupDirectory = Path.Combine(workspace.BackupsDirectory, SafeName(profile.VersionId));
        Directory.CreateDirectory(backupDirectory);
        var destination = Path.Combine(backupDirectory,
            $"{SafeName(world.Name)}-{DateTime.Now:yyyyMMdd-HHmmss}.zip");
        ZipFile.CreateFromDirectory(world.FullPath, destination, CompressionLevel.Optimal, false);
        return destination;
    }

    public void RestoreWorldBackup(JavaWorkspace workspace, JavaProfile profile,
        string backupPath, string worldName)
    {
        var backupsRoot = Path.GetFullPath(workspace.BackupsDirectory);
        var fullBackup = Path.GetFullPath(backupPath);
        if (!fullBackup.StartsWith(backupsRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
            !File.Exists(fullBackup))
            throw new InvalidOperationException("La copia de seguridad no pertenece a este workspace.");

        var safeName = SafeName(worldName);
        var targetRoot = Path.GetFullPath(Path.Combine(workspace.GetGameDirectory(profile), "saves"));
        var target = Path.GetFullPath(Path.Combine(targetRoot, safeName));
        if (!target.StartsWith(targetRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Nombre de mundo no válido.");
        Directory.CreateDirectory(target);

        using var archive = ZipFile.OpenRead(fullBackup);
        foreach (var entry in archive.Entries)
        {
            var relative = entry.FullName.Replace('/', Path.DirectorySeparatorChar);
            var destination = Path.GetFullPath(Path.Combine(target, relative));
            if (!destination.StartsWith(target + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("La copia contiene rutas fuera del mundo de destino.");
            if (relative.EndsWith(Path.DirectorySeparatorChar))
            {
                Directory.CreateDirectory(destination);
                continue;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            entry.ExtractToFile(destination, overwrite: true);
        }
    }

    public string ImportPack(JavaWorkspace workspace, JavaProfile profile, string sourceFile, string kind)
    {
        if (!File.Exists(sourceFile))
            throw new InvalidOperationException("El archivo seleccionado no existe.");
        var folder = kind == Shader ? "shaders" : "resourcepacks";
        var destinationDirectory = Path.Combine(workspace.GetGameDirectory(profile), folder);
        Directory.CreateDirectory(destinationDirectory);
        var destination = Path.Combine(destinationDirectory, Path.GetFileName(sourceFile));
        File.Copy(sourceFile, destination, true);
        return destination;
    }

    private static long DirectorySize(string path)
    {
        try
        {
            return Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories)
                .Sum(file => new FileInfo(file).Length);
        }
        catch
        {
            return 0;
        }
    }

    private static string SafeName(string value)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var clean = new string(value.Select(character => invalid.Contains(character) ? '_' : character).ToArray()).Trim();
        return string.IsNullOrWhiteSpace(clean) ? "recurso" : clean;
    }
}
