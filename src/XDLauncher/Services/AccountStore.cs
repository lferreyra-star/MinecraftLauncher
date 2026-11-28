using System.Text.Json;
using System.Text.Json.Serialization;
using XdLauncher.Infrastructure;

namespace XdLauncher.Services;

public sealed class StoredAccount
{
    [JsonPropertyName("protectedRefreshToken")] public string? ProtectedRefreshToken { get; set; }
    [JsonPropertyName("gamertag")] public string? Gamertag { get; set; }
    [JsonPropertyName("avatarUrl")] public string? AvatarUrl { get; set; }
    [JsonPropertyName("gamerscore")] public string? Gamerscore { get; set; }
    [JsonPropertyName("xuid")] public string? Xuid { get; set; }
    [JsonPropertyName("savedAt")] public DateTimeOffset SavedAt { get; set; }
}

public static class AccountStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private static readonly DpapiSecureStore SecureStore = new();

    public static void Save(string? refreshToken, Models.PlayerProfile? profile)
    {
        try
        {
            var stored = new StoredAccount
            {
                Gamertag = profile?.Gamertag,
                AvatarUrl = profile?.AvatarUrl,
                Gamerscore = profile?.Gamerscore,
                Xuid = profile?.Xuid,
                SavedAt = DateTimeOffset.Now,
                ProtectedRefreshToken = string.IsNullOrWhiteSpace(refreshToken)
                    ? null
                    : Convert.ToBase64String(Protect(refreshToken))
            };

            Directory.CreateDirectory(Paths.AppDataRoot);
            var temp = Paths.AccountFile + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(stored, JsonOptions));
            File.Move(temp, Paths.AccountFile, true);
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "No se pudo guardar la cuenta cifrada.");
        }
    }

    public static (string? RefreshToken, StoredAccount? Stored) Load()
    {
        try
        {
            if (!File.Exists(Paths.AccountFile))
                return (null, null);

            var stored = JsonSerializer.Deserialize<StoredAccount>(File.ReadAllText(Paths.AccountFile), JsonOptions);
            if (stored?.ProtectedRefreshToken is null)
                return (null, stored);

            var token = Unprotect(Convert.FromBase64String(stored.ProtectedRefreshToken));
            return (token, stored);
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "No se pudo cargar la cuenta cifrada.");
            return (null, null);
        }
    }

    public static void Delete()
    {
        try
        {
            if (File.Exists(Paths.AccountFile))
                File.Delete(Paths.AccountFile);
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "No se pudo borrar la cuenta guardada.");
        }
    }

    public static byte[] Protect(string text) => SecureStore.Protect(System.Text.Encoding.UTF8.GetBytes(text));

    public static string Unprotect(byte[] data) => System.Text.Encoding.UTF8.GetString(SecureStore.Unprotect(data));

    public static byte[] ProtectBytes(byte[] data) => SecureStore.Protect(data);

    public static byte[] UnprotectBytes(byte[] data) => SecureStore.Unprotect(data);
}
