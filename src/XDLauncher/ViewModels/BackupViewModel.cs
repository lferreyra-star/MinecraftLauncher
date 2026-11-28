using System.Collections.ObjectModel;
using System.Text.Json;
using XdLauncher.Core;
using XdLauncher.Services;

namespace XdLauncher.ViewModels;

public sealed record BackupFileEntry(string Name, string Path, string SizeText, DateTimeOffset CreatedAt);

public sealed class BackupViewModel : ObservableObject
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public BackupViewModel()
    {
        RefreshCommand = new RelayCommand(Refresh);
        OpenFolderCommand = new RelayCommand(() => FileOps.OpenFolder(Paths.BackupsDirectory));
        OpenBackupCommand = new RelayCommand<string>(path =>
        {
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
                FileOps.ShowInExplorer(path);
        });
        Refresh();
    }

    public ObservableCollection<BackupFileEntry> Backups { get; } = [];
    public RelayCommand RefreshCommand { get; }
    public RelayCommand OpenFolderCommand { get; }
    public RelayCommand<string> OpenBackupCommand { get; }
    public string Location => Paths.BackupsDirectory;
    public string EmptyMessage => Backups.Count == 0
        ? "No hay copias de seguridad en esta carpeta. Las migraciones y los respaldos de mundos aparecerán aquí."
        : string.Empty;

    private void Refresh()
    {
        Backups.Clear();
        foreach (var directory in new[] { Paths.BackupsDirectory, Path.Combine(Paths.BackupsDirectory, "migration") })
        {
            if (!Directory.Exists(directory))
                continue;
            try
            {
                foreach (var file in Directory.EnumerateFiles(directory, "*.zip", SearchOption.TopDirectoryOnly)
                             .OrderByDescending(File.GetLastWriteTimeUtc))
                {
                    var info = new FileInfo(file);
                    Backups.Add(new BackupFileEntry(info.Name, file,
                        $"{info.Length / 1024d / 1024d:0.#} MB", info.LastWriteTimeUtc));
                }
            }
            catch (Exception ex)
            {
                LogService.Warn("No se pudieron enumerar copias de seguridad: " + ex.Message);
            }
        }

        OnPropertyChanged(nameof(EmptyMessage));
    }
}
