using System.Text.Json;
using XdLauncher.Core;
using XdLauncher.Infrastructure;

namespace XdLauncher.Tests;

public static class MigrationTests
{
    public static void MigratesV3PreservingUnknownFieldsAndOriginals()
    {
        var root = NewRoot();
        try
        {
            var settings = """
            {
              "schemaVersion": 3,
              "theme": "Eclipse Dark",
              "futureFeature": { "enabled": true },
              "java": { "memoryMb": 6144 }
            }
            """;
            File.WriteAllText(Path.Combine(root, "settings.json"), settings);
            File.WriteAllText(Path.Combine(root, "account.json"), "{\"gamertag\":\"XD\"}");
            File.WriteAllText(Path.Combine(root, "xd-session.json"), "{\"email\":\"user@example.test\"}");
            Directory.CreateDirectory(Path.Combine(root, "MinecraftLauncher", "Premium"));
            File.WriteAllText(Path.Combine(root, "MinecraftLauncher", "Premium", "profiles.json"), "[]");

            var service = new MigrationService(new FixedClock());
            var report = service.Migrate(root);
            service.SaveReport(root, report);

            Check.True(report.Success, "La migración no debe tener incidencias: " + string.Join("; ", report.Issues));
            Check.Equal(3, report.SchemaFrom, "El esquema de origen debe detectarse.");
            Check.Equal(5, report.SchemaTo, "El esquema de destino debe ser 5.");
            Check.True(report.FilesBackedUp >= 4, "Deben respaldarse todos los archivos relevantes.");
            Check.True(report.BackupFile is not null && File.Exists(report.BackupFile), "Debe existir el ZIP de respaldo.");
            Check.True(File.Exists(Path.Combine(root, "settings.json.v3.bak")), "Debe conservarse el original.");
            Check.True(File.Exists(Path.Combine(root, "migration-report.json")), "Debe guardarse el informe.");

            using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "settings.json")));
            Check.Equal(5, document.RootElement.GetProperty("schemaVersion").GetInt32(), "El esquema debe actualizarse.");
            Check.Equal("XD Universe", document.RootElement.GetProperty("theme").GetString(), "Debe aplicarse la identidad XD Universe.");
            Check.True(document.RootElement.GetProperty("futureFeature").GetProperty("enabled").GetBoolean(),
                "Deben conservarse propiedades desconocidas.");
            Check.Equal(6144, document.RootElement.GetProperty("java").GetProperty("memoryMb").GetInt32(),
                "Deben conservarse los ajustes anidados.");
            Check.Equal("Verde Neón", document.RootElement.GetProperty("accent").GetString(), "Debe aplicarse el acento neón.");
            Check.Equal(3, document.RootElement.GetProperty("migration").GetProperty("schemaFrom").GetInt32(),
                "Debe registrarse el origen de la migración.");

            Check.Equal("{\"gamertag\":\"XD\"}", File.ReadAllText(Path.Combine(root, "account.json")),
                "account.json no debe modificarse.");
            Check.True(report.Entries.Any(entry => entry.Status == "preserved"), "Debe inventariarse la configuración preservada.");
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    public static void SecondRunIsIdempotent()
    {
        var root = NewRoot();
        try
        {
            File.WriteAllText(Path.Combine(root, "settings.json"), "{\"schemaVersion\":5,\"theme\":\"XD Universe\"}");
            var service = new MigrationService(new FixedClock());
            var report = service.Migrate(root);

            Check.True(report.Success, "Una instalación ya migrada no debe dar errores.");
            Check.Equal(5, report.SchemaFrom, "Debe detectarse el esquema actual.");
            Check.True(report.Entries.All(entry => entry.Status != "migrated"), "No debe reescribir la configuración.");
            Check.True(report.BackupFile is null, "Sin cambios no debe crear copias innecesarias.");
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    public static void CorruptSettingsAreLeftUntouched()
    {
        var root = NewRoot();
        try
        {
            var broken = "{ esto no es json";
            File.WriteAllText(Path.Combine(root, "settings.json"), broken);
            var service = new MigrationService(new FixedClock());

            var report = service.Migrate(root);
            Check.True(report.Issues.Count > 0, "Un JSON corrupto debe informarse como incidencia.");
            Check.True(report.Entries.All(entry => entry.Status != "migrated"), "No debe migrarse un JSON corrupto.");
            Check.Equal(broken, File.ReadAllText(Path.Combine(root, "settings.json")),
                "El archivo corrupto debe conservarse para que el usuario no pierda datos.");
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    public static void NewerSchemaIsNotDowngraded()
    {
        var root = NewRoot();
        try
        {
            var original = "{\"schemaVersion\":99,\"theme\":\"Future\"}";
            File.WriteAllText(Path.Combine(root, "settings.json"), original);
            var report = new MigrationService(new FixedClock()).Migrate(root);

            Check.True(report.Issues.Count > 0, "Debe advertirse de un esquema más nuevo.");
            Check.Equal(original, File.ReadAllText(Path.Combine(root, "settings.json")),
                "No debe degradarse un esquema más nuevo.");
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    private static string NewRoot()
    {
        var path = Path.Combine(Path.GetTempPath(), "xd-migration-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private sealed class FixedClock : IClock
    {
        public DateTimeOffset UtcNow { get; } = new(2026, 11, 27, 12, 0, 0, TimeSpan.Zero);
        public DateTimeOffset LocalNow { get; } = new(2026, 11, 27, 7, 0, 0, TimeSpan.FromHours(-5));
    }
}
