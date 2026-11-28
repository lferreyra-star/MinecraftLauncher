using System.IO.Compression;
using System.Text.Json;
using XdLauncher.Core;

namespace XdLauncher.Infrastructure;

public sealed class MigrationService : IMigrationService
{
    private static readonly string[] RootFiles = ["settings.json", "account.json", "xd-session.json"];
    private static readonly string[] PreservedFiles =
    [
        "MinecraftLauncher/Premium/profiles.json",
        "MinecraftLauncher/Premium/workspace.json",
        "MinecraftLauncher/NoPremium/profiles.json",
        "MinecraftLauncher/NoPremium/workspace.json",
        "MinecraftLauncher/Premium/mods-library.json",
        "MinecraftLauncher/NoPremium/mods-library.json",
        "MinecraftLauncher/Premium/modpacks-library.json",
        "MinecraftLauncher/NoPremium/modpacks-library.json"
    ];

    private readonly IClock _clock;
    private readonly JsonFileStore _store = new();

    public MigrationService(IClock? clock = null) => _clock = clock ?? new SystemClock();

    public MigrationReport Migrate(string dataRoot, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataRoot);
        var report = new MigrationReport
        {
            StartedAt = _clock.LocalNow,
            SchemaTo = MigrationSchema.CurrentVersion
        };

        if (!Directory.Exists(dataRoot))
        {
            report.Issues.Add($"La carpeta de datos no existe: {dataRoot}");
            return Finish(report);
        }

        var settingsPath = Path.Combine(dataRoot, "settings.json");
        JsonDocument? document = null;
        string? originalJson = null;
        var schemaFrom = MigrationSchema.CurrentVersion;

        if (File.Exists(settingsPath))
        {
            originalJson = File.ReadAllText(settingsPath);
            try
            {
                document = JsonDocument.Parse(originalJson, new JsonDocumentOptions
                {
                    AllowTrailingCommas = true,
                    CommentHandling = JsonCommentHandling.Skip
                });
            }
            catch (JsonException exception)
            {
                report.Issues.Add($"settings.json no es válido; se conservó sin cambios: {exception.Message}");
                return Finish(report);
            }

            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                report.Issues.Add("settings.json no contiene un objeto JSON; no se modificó.");
                document.Dispose();
                return Finish(report);
            }

            if (document.RootElement.TryGetProperty("schemaVersion", out var version) &&
                version.TryGetInt32(out var parsed))
                schemaFrom = parsed;
        }
        else
        {
            report.Entries.Add(new MigrationEntry("settings.json", "missing", "Se creará con valores predeterminados."));
        }

        report.SchemaFrom = schemaFrom;

        if (schemaFrom > MigrationSchema.CurrentVersion)
        {
            report.Issues.Add($"settings.json es más reciente ({schemaFrom}) que este launcher ({MigrationSchema.CurrentVersion}); no se degradó.");
            document?.Dispose();
            return Finish(report);
        }

        if (schemaFrom == MigrationSchema.CurrentVersion && originalJson is not null)
        {
            report.Entries.Add(new MigrationEntry("settings.json", "up-to-date"));
            document?.Dispose();
            InventoryPreservedFiles(dataRoot, report);
            return Finish(report);
        }

        string? backupFile;
        try
        {
            backupFile = CreateBackup(dataRoot, report, cancellationToken);
        }
        catch (Exception ex)
        {
            report.Issues.Add($"No se pudo crear la copia de seguridad; no se modificaron datos: {ex.Message}");
            document?.Dispose();
            return Finish(report);
        }

        report.BackupFile = backupFile;
        cancellationToken.ThrowIfCancellationRequested();

        if (originalJson is not null && document is not null)
        {
            try
            {
                var migrated = UpgradeSettings(document.RootElement, schemaFrom, Path.GetFileName(backupFile));
                var backupOfOriginal = settingsPath + $".v{schemaFrom}.bak";
                if (!File.Exists(backupOfOriginal))
                    File.WriteAllText(backupOfOriginal, originalJson);

                var temporary = settingsPath + ".tmp";
                File.WriteAllText(temporary, migrated);
                File.Move(temporary, settingsPath, true);
                report.Entries.Add(new MigrationEntry("settings.json", "migrated", $"{schemaFrom} → {MigrationSchema.CurrentVersion}"));
            }
            catch (Exception ex)
            {
                report.Issues.Add($"No se pudo migrar settings.json; el original sigue intacto: {ex.Message}");
            }
            finally
            {
                document.Dispose();
            }
        }

        InventoryPreservedFiles(dataRoot, report);
        return Finish(report);
    }

    public void SaveReport(string dataRoot, MigrationReport report)
        => _store.Write(Path.Combine(dataRoot, "migration-report.json"), report);

    private string CreateBackup(string dataRoot, MigrationReport report, CancellationToken cancellationToken)
    {
        var backupDirectory = Path.Combine(dataRoot, "backups", "migration");
        Directory.CreateDirectory(backupDirectory);
        var path = Path.Combine(backupDirectory, $"XD_1.x_{_clock.LocalNow:yyyyMMdd_HHmmss}.zip");

        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var name in RootFiles)
        {
            var file = Path.Combine(dataRoot, name);
            if (!File.Exists(file))
                continue;
            cancellationToken.ThrowIfCancellationRequested();
            archive.CreateEntryFromFile(file, name);
            report.Entries.Add(new MigrationEntry(name, "backed-up"));
        }

        var javaRoot = Path.Combine(dataRoot, "MinecraftLauncher");
        if (Directory.Exists(javaRoot))
        {
            foreach (var file in Directory.EnumerateFiles(javaRoot, "*.json", SearchOption.AllDirectories).Take(200))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var relative = Path.GetRelativePath(dataRoot, file).Replace('\\', '/');
                archive.CreateEntryFromFile(file, relative);
                report.Entries.Add(new MigrationEntry(relative, "backed-up"));
            }
        }

        return path;
    }

    private string UpgradeSettings(JsonElement root, int schemaFrom, string backupName)
    {
        var applyIdentity = schemaFrom < 5;
        var themeWritten = false;
        var accentWritten = false;
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            foreach (var property in root.EnumerateObject())
            {
                if (property.NameEquals("schemaVersion"))
                {
                    writer.WriteNumber("schemaVersion", MigrationSchema.CurrentVersion);
                    continue;
                }
                if (property.NameEquals("migration"))
                    continue;
                if (applyIdentity && property.NameEquals("theme"))
                {
                    writer.WriteString("theme", "XD Universe");
                    themeWritten = true;
                    continue;
                }
                if (applyIdentity && property.NameEquals("accent"))
                {
                    writer.WriteString("accent", "Verde Neón");
                    accentWritten = true;
                    continue;
                }
                property.WriteTo(writer);
            }

            if (applyIdentity && !themeWritten)
                writer.WriteString("theme", "XD Universe");
            if (applyIdentity && !accentWritten)
                writer.WriteString("accent", "Verde Neón");

            writer.WritePropertyName("migration");
            writer.WriteStartObject();
            writer.WriteNumber("schemaFrom", schemaFrom);
            writer.WriteNumber("schemaTo", MigrationSchema.CurrentVersion);
            writer.WriteString("migratedAt", _clock.UtcNow);
            writer.WriteString("backupFile", backupName);
            writer.WriteEndObject();
            writer.WriteEndObject();
        }
        return System.Text.Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void InventoryPreservedFiles(string dataRoot, MigrationReport report)
    {
        foreach (var relative in PreservedFiles)
        {
            var path = Path.Combine(dataRoot, relative.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(path))
                report.Entries.Add(new MigrationEntry(relative, "preserved"));
        }
    }

    private MigrationReport Finish(MigrationReport report)
    {
        report.FinishedAt = _clock.LocalNow;
        return report;
    }
}
