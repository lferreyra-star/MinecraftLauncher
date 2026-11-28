using System.Text.Json;

namespace XdLauncher.Infrastructure;

public sealed class JsonFileStore
{
    private static readonly JsonSerializerOptions DefaultOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip
    };

    private readonly JsonSerializerOptions _options;

    public JsonFileStore(JsonSerializerOptions? options = null) => _options = options ?? DefaultOptions;

    public bool TryRead<T>(string path, out T? value)
    {
        value = default;
        if (!File.Exists(path))
            return false;

        try
        {
            value = JsonSerializer.Deserialize<T>(File.ReadAllText(path), _options);
            return value is not null;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public void Write<T>(string path, T value)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        var temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(value, _options));
        File.Move(temporary, path, true);
    }

    public JsonDocument? ReadDocument(string path)
    {
        if (!File.Exists(path))
            return null;
        try
        {
            return JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions
            {
                AllowTrailingCommas = true,
                CommentHandling = JsonCommentHandling.Skip
            });
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
