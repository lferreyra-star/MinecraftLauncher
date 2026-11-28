namespace XdLauncher.Core;

public static class MigrationSchema
{
    public const int CurrentVersion = 5;
}

public sealed record MigrationMetadata
{
    public int SchemaFrom { get; set; }
    public int SchemaTo { get; set; }
    public string? BackupFile { get; set; }
    public DateTimeOffset MigratedAt { get; set; }
}

public sealed record MigrationEntry(string RelativePath, string Status, string? Detail = null);

public sealed record MigrationReport
{
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset FinishedAt { get; set; }
    public int SchemaFrom { get; set; }
    public int SchemaTo { get; set; }
    public string? BackupFile { get; set; }
    public List<MigrationEntry> Entries { get; } = [];
    public List<string> Issues { get; } = [];

    public bool Success => Issues.Count == 0;
    public int FilesBackedUp => Entries.Count(entry => entry.Status == "backed-up");
    public int FilesMigrated => Entries.Count(entry => entry.Status == "migrated");
}

public interface IMigrationService
{
    MigrationReport Migrate(string dataRoot, CancellationToken cancellationToken = default);

    void SaveReport(string dataRoot, MigrationReport report);
}
