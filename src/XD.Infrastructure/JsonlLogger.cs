using System.Text.Json;
using XdLauncher.Core;

namespace XdLauncher.Infrastructure;

public sealed class JsonlLogger : IAppLogger, IDisposable
{
    private readonly object _gate = new();
    private readonly string _directory;
    private readonly IClock _clock;
    private string? _currentFile;
    private DateOnly _currentDate;

    public JsonlLogger(string directory, IClock clock)
    {
        _directory = directory;
        _clock = clock;
        Directory.CreateDirectory(directory);
        RollIfNeeded();
    }

    public string? CurrentFile => _currentFile;

    public void Log(AppLogLevel level, string eventName, IReadOnlyDictionary<string, object?>? fields = null, Exception? exception = null)
    {
        try
        {
            lock (_gate)
            {
                RollIfNeeded();
                if (_currentFile is null)
                    return;

                var record = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
                {
                    ["timestamp"] = _clock.UtcNow,
                    ["level"] = level.ToString().ToUpperInvariant(),
                    ["event"] = SecretRedactor.Scrub(eventName),
                    ["fields"] = SecretRedactor.ScrubFields(fields),
                    ["exception"] = exception is null ? null : SecretRedactor.Scrub(exception.ToString())
                };

                var line = JsonSerializer.Serialize(record) + Environment.NewLine;
                File.AppendAllText(_currentFile, line);
                Cleanup();
            }
        }
        catch
        {
        }
    }

    public void Dispose()
    {
    }

    private void RollIfNeeded()
    {
        var today = DateOnly.FromDateTime(_clock.LocalNow.DateTime);
        if (_currentFile is not null && today == _currentDate)
            return;

        _currentDate = today;
        _currentFile = Path.Combine(_directory, $"structured-{today:yyyyMMdd}.jsonl");
    }

    private void Cleanup()
    {
        try
        {
            foreach (var file in Directory.EnumerateFiles(_directory, "structured-*.jsonl")
                         .OrderDescending()
                         .Skip(10))
                File.Delete(file);
        }
        catch
        {
        }
    }
}
