using System.Collections.ObjectModel;
using System.Windows;
using XdLauncher.Core;
using XdLauncher.Services;

namespace XdLauncher.ViewModels;

/// <summary>Estado del gestor de recursos: packs, shaders, datapacks, mundos y backups.</summary>
public sealed class JavaResourcesViewModel : ObservableObject
{
    private readonly JavaViewModel _java;
    private readonly DialogService _dialogs;
    private readonly JavaResourceService _resources = new();
    private string _selectedKind = "Todo";
    private string _statusMessage = "Listo.";
    private bool _isBusy;

    public JavaResourcesViewModel(JavaViewModel java, DialogService dialogs)
    {
        _java = java;
        _dialogs = dialogs;
        Items = [];
        Kinds = ["Todo", JavaResourceService.ResourcePack, JavaResourceService.Shader,
            JavaResourceService.DataPack, JavaResourceService.World];

        RefreshCommand = new AsyncRelayCommand(RefreshAsync, () => !IsBusy, OnError);
        BackupCommand = new AsyncRelayCommand<JavaResourceEntry>(BackupAsync,
            item => !IsBusy && item is { Kind: JavaResourceService.World }, OnError);
        RestoreCommand = new AsyncRelayCommand(RestoreAsync, () => !IsBusy, OnError);
        ImportCommand = new AsyncRelayCommand(ImportAsync, () => !IsBusy, OnError);
        OpenFolderCommand = new RelayCommand(OpenFolder);
    }

    public ObservableCollection<JavaResourceEntry> Items { get; }
    public IReadOnlyList<string> Kinds { get; }

    public AsyncRelayCommand RefreshCommand { get; }
    public AsyncRelayCommand<JavaResourceEntry> BackupCommand { get; }
    public AsyncRelayCommand RestoreCommand { get; }
    public AsyncRelayCommand ImportCommand { get; }
    public RelayCommand OpenFolderCommand { get; }

    public string SelectedKind
    {
        get => _selectedKind;
        set
        {
            if (!SetProperty(ref _selectedKind, value))
                return;
            _ = RefreshAsync();
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (!SetProperty(ref _isBusy, value))
                return;
            RefreshCommand.RaiseCanExecuteChanged();
            BackupCommand.RaiseCanExecuteChanged();
            RestoreCommand.RaiseCanExecuteChanged();
            ImportCommand.RaiseCanExecuteChanged();
        }
    }

    public bool HasItems => Items.Count > 0;
    public string TargetLabel => _java.SelectedVersion?.Id ?? "Sin versión seleccionada";

    public async Task InitializeAsync()
    {
        try
        {
            await _java.EnsureLoadedAsync();
            OnPropertyChanged(nameof(TargetLabel));
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            OnError(ex);
        }
    }

    private (JavaWorkspace Workspace, JavaProfile Profile) GetTarget()
    {
        var version = _java.SelectedVersion
            ?? throw new InvalidOperationException("Selecciona una versión Java para gestionar recursos.");
        return (_java.ActiveWorkspace, _java.ActiveStore.GetOrCreate(version.Id));
    }

    private async Task RefreshAsync()
    {
        IsBusy = true;
        try
        {
            var (workspace, profile) = GetTarget();
            var entries = await Task.Run(() => _resources.List(workspace, profile));
            await RunOnUiAsync(() =>
            {
                Items.Clear();
                foreach (var entry in entries.Where(item =>
                             SelectedKind == "Todo" || string.Equals(item.Kind, SelectedKind, StringComparison.OrdinalIgnoreCase)))
                    Items.Add(entry);
                OnPropertyChanged(nameof(HasItems));
                OnPropertyChanged(nameof(TargetLabel));
            });
            StatusMessage = $"{Items.Count} recurso(s) en {workspace.GetGameDirectory(profile)}.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task BackupAsync(JavaResourceEntry? entry)
    {
        if (entry is null)
            return;
        IsBusy = true;
        try
        {
            var (workspace, profile) = GetTarget();
            var backup = await Task.Run(() => _resources.BackupWorld(workspace, profile, entry));
            StatusMessage = $"Copia creada: {backup}.";
            ToastHub.Success($"Mundo '{entry.Name}' respaldado.");
            await RefreshAsync();
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task RestoreAsync()
    {
        var files = _dialogs.PickZipFiles();
        var file = files?.FirstOrDefault();
        if (file is null)
            return;

        var name = _dialogs.Prompt("Restaurar mundo", "Nombre del mundo restaurado", "Mundo restaurado");
        if (string.IsNullOrWhiteSpace(name))
            return;

        IsBusy = true;
        try
        {
            var (workspace, profile) = GetTarget();
            await Task.Run(() => _resources.RestoreWorldBackup(workspace, profile, file, name));
            StatusMessage = $"Mundo restaurado como '{name}'.";
            ToastHub.Success("Copia restaurada correctamente.");
            await RefreshAsync();
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task ImportAsync()
    {
        var files = _dialogs.PickZipFiles();
        var file = files?.FirstOrDefault();
        if (file is null)
            return;

        var kind = string.Equals(SelectedKind, JavaResourceService.Shader, StringComparison.OrdinalIgnoreCase)
            ? JavaResourceService.Shader
            : JavaResourceService.ResourcePack;
        IsBusy = true;
        try
        {
            var (workspace, profile) = GetTarget();
            var destination = await Task.Run(() => _resources.ImportPack(workspace, profile, file, kind));
            StatusMessage = $"Recurso importado: {destination}.";
            ToastHub.Success("Recurso importado.");
            await RefreshAsync();
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void OpenFolder()
    {
        try
        {
            var (workspace, profile) = GetTarget();
            FileOps.OpenFolder(workspace.GetGameDirectory(profile));
        }
        catch (Exception ex)
        {
            OnError(ex);
        }
    }

    private void OnError(Exception exception)
    {
        LogService.Error(exception, "Error en el gestor de recursos Java.");
        StatusMessage = exception.Message;
        _dialogs.ShowError("Recursos Java", exception.Message);
    }

    private static async Task RunOnUiAsync(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
            action();
        else
            await dispatcher.InvokeAsync(action);
    }
}
