using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Net.Sockets;
using System.Text.Json;
using XdLauncher.Core;
using XdLauncher.Services;

namespace XdLauncher.ViewModels;

public sealed class ServerEntry
{
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 25565;
    public string Status { get; set; } = "Sin medir";
    public string LatencyText { get; set; } = "—";
}

public sealed class ServersViewModel : ObservableObject
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private string _newHost = string.Empty;
    private string _newPort = "25565";
    private string _statusMessage = "Añade un servidor y pulsa Comprobar para medir su latencia real.";

    public ServersViewModel()
    {
        Load();
        AddCommand = new RelayCommand(Add);
        RemoveCommand = new RelayCommand<ServerEntry>(Remove);
        CheckCommand = new AsyncRelayCommand(CheckAllAsync);
    }

    public ObservableCollection<ServerEntry> Servers { get; } = [];
    public RelayCommand AddCommand { get; }
    public RelayCommand<ServerEntry> RemoveCommand { get; }
    public AsyncRelayCommand CheckCommand { get; }

    public string NewHost
    {
        get => _newHost;
        set => SetProperty(ref _newHost, value);
    }

    public string NewPort
    {
        get => _newPort;
        set => SetProperty(ref _newPort, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public string EmptyMessage => Servers.Count == 0
        ? "Todavía no hay servidores favoritos."
        : string.Empty;

    private void Add()
    {
        var host = NewHost.Trim();
        if (!int.TryParse(NewPort.Trim(), out var port) || port is < 1 or > 65535)
        {
            StatusMessage = "Puerto no válido. Usa un número entre 1 y 65535.";
            return;
        }
        if (string.IsNullOrWhiteSpace(host) || Servers.Any(server =>
                server.Host.Equals(host, StringComparison.OrdinalIgnoreCase) && server.Port == port))
        {
            StatusMessage = "Ese servidor ya está en la lista.";
            return;
        }

        Servers.Add(new ServerEntry { Host = host, Port = port });
        NewHost = string.Empty;
        StatusMessage = $"Servidor {host}:{port} añadido. Pulsa Comprobar para medirlo.";
        Save();
        OnPropertyChanged(nameof(EmptyMessage));
    }

    private void Remove(ServerEntry? server)
    {
        if (server is null || !Servers.Remove(server))
            return;
        Save();
        StatusMessage = $"Servidor {server.Host}:{server.Port} eliminado.";
        OnPropertyChanged(nameof(EmptyMessage));
    }

    private async Task CheckAllAsync()
    {
        if (Servers.Count == 0)
        {
            StatusMessage = "No hay servidores que comprobar.";
            return;
        }

        StatusMessage = "Comprobando servidores…";
        await Task.WhenAll(Servers.Select(PingAsync));
        var online = Servers.Count(server => server.Status == "En línea");
        StatusMessage = $"Comprobación finalizada: {online} de {Servers.Count} servidores responden.";
        Save();
    }

    private static async Task PingAsync(ServerEntry server)
    {
        var stopwatch = Stopwatch.StartNew();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(4));
        try
        {
            using var client = new TcpClient();
            await client.ConnectAsync(server.Host, server.Port, timeout.Token);
            stopwatch.Stop();
            server.Status = "En línea";
            server.LatencyText = $"{stopwatch.ElapsedMilliseconds} ms";
        }
        catch (OperationCanceledException)
        {
            server.Status = "Sin respuesta";
            server.LatencyText = "> 4000 ms";
        }
        catch (Exception exception)
        {
            server.Status = "Sin respuesta";
            server.LatencyText = exception.GetType().Name;
        }
    }

    private void Load()
    {
        try
        {
            var path = ServerFile;
            if (!File.Exists(path))
                return;
            var loaded = JsonSerializer.Deserialize<List<ServerEntry>>(File.ReadAllText(path), JsonOptions);
            if (loaded is null)
                return;
            foreach (var server in loaded.Where(server => !string.IsNullOrWhiteSpace(server.Host)))
                Servers.Add(server);
        }
        catch (Exception ex)
        {
            LogService.Warn("No se pudo leer servers.json: " + ex.Message);
        }
    }

    private void Save()
    {
        try
        {
            var path = ServerFile;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var temporary = path + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(Servers.ToList(), JsonOptions));
            File.Move(temporary, path, true);
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "No se pudo guardar servers.json.");
            StatusMessage = "No se pudieron guardar los servidores favoritos.";
        }
    }

    private static string ServerFile => Path.Combine(Paths.AppDataRoot, "servers.json");
}
