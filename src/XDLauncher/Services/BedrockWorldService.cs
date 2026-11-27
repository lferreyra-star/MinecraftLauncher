using System.IO.Compression;
using XdLauncher.Models;

namespace XdLauncher.Services;

/// <summary>
/// Gestiona mundos de Minecraft Bedrock desde las carpetas oficiales de com.mojang.
/// No modifica archivos protegidos de Windows ni paquetes de la Microsoft Store.
/// </summary>
public sealed class BedrockWorldService
{
    public string WorldsDirectory(InstallationChannel channel)
    {
        var family = channel == InstallationChannel.Preview
            ? Paths.PreviewPackageFamily
            : Paths.RetailPackageFamily;
        return Path.Combine(Paths.GetComMojangPathOrExpected(family), "minecraftWorlds");
    }

    public string BackupsDirectory(InstallationChannel channel)
        => Path.Combine(Paths.BackupsDirectory, "Bedrock", channel.ToString());

    public IReadOnlyList<JavaResourceEntry> List(string worldsDirectory)
    {
        if (!Directory.Exists(worldsDirectory))
            return [];

        var result = new List<JavaResourceEntry>();
        foreach (var directory in Directory.EnumerateDirectories(worldsDirectory)
                     .Where(path => File.Exists(Path.Combine(path, "level.dat"))))
        {
            var nameFile = Path.Combine(directory, "levelname.txt");
            var name = File.Exists(nameFile)
                ? File.ReadAllText(nameFile).Trim()
                : Path.GetFileName(directory);
            var size = 0L;
            try
            {
                size = Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories)
                    .Sum(file => new FileInfo(file).Length);
            }
            catch
            {
                // Un mundo con archivos bloqueados todavía puede listarse.
            }
            result.Add(new JavaResourceEntry(
                string.IsNullOrWhiteSpace(name) ? Path.GetFileName(directory) : name,
                directory,
                "Mundo",
                size,
                Directory.GetLastWriteTimeUtc(directory)));
        }
        return result.OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public string Backup(string worldsDirectory, string backupsDirectory, JavaResourceEntry world)
    {
        var root = Path.GetFullPath(worldsDirectory);
        var source = Path.GetFullPath(world.FullPath);
        if (!source.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
            !Directory.Exists(source))
            throw new InvalidOperationException("El mundo seleccionado no pertenece a esta instalación.");

        Directory.CreateDirectory(backupsDirectory);
        var safeName = SafeName(world.Name);
        var destination = Path.Combine(backupsDirectory,
            $"{safeName}-{DateTime.Now:yyyyMMdd-HHmmss}.zip");
        ZipFile.CreateFromDirectory(source, destination, CompressionLevel.Optimal, false);
        return destination;
    }

    public void Restore(string worldsDirectory, string backupsDirectory, string backupPath, string worldName)
    {
        var backupsRoot = Path.GetFullPath(backupsDirectory);
        var source = Path.GetFullPath(backupPath);
        if (!source.StartsWith(backupsRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
            !File.Exists(source))
            throw new InvalidOperationException("La copia no pertenece a esta instalación.");

        var worldsRoot = Path.GetFullPath(worldsDirectory);
        Directory.CreateDirectory(worldsRoot);
        var target = Path.GetFullPath(Path.Combine(worldsRoot, SafeName(worldName)));
        if (!target.StartsWith(worldsRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Nombre de mundo no válido.");
        Directory.CreateDirectory(target);

        using var archive = ZipFile.OpenRead(source);
        foreach (var entry in archive.Entries)
        {
            var relative = entry.FullName.Replace('/', Path.DirectorySeparatorChar);
            var destination = Path.GetFullPath(Path.Combine(target, relative));
            if (!destination.StartsWith(target + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("La copia contiene rutas fuera del mundo.");
            if (relative.EndsWith(Path.DirectorySeparatorChar))
            {
                Directory.CreateDirectory(destination);
                continue;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            entry.ExtractToFile(destination, overwrite: true);
        }
    }

    private static string SafeName(string value)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var clean = new string(value.Select(character => invalid.Contains(character) ? '_' : character).ToArray()).Trim();
        return string.IsNullOrWhiteSpace(clean) ? "mundo" : clean;
    }
}
