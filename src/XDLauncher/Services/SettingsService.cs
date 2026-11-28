using System.Text.Json;
using System.Text.Json.Serialization;
using XdLauncher.Core;

namespace XdLauncher.Services;

public sealed class TouchPointSetting
{
    public double X { get; set; }
    public double Y { get; set; }
}

/// <summary>Persisted configuration for the phone-to-PC streaming feature.</summary>
public sealed class MobileConnectSettings
{
    public string LastSerial { get; set; } = string.Empty;
    public string LastWifiAddress { get; set; } = string.Empty;
    public bool AutoReconnect { get; set; } = true;
    public string Quality { get; set; } = "HD";
    public int MaxFps { get; set; } = 60;
    public bool AudioEnabled { get; set; } = true;
    public bool StayAwake { get; set; } = true;
    public bool ShowTouches { get; set; }
    public bool TouchMappingEnabled { get; set; }
    public bool KeyboardMouseEnabled { get; set; } = true;
    public double JoystickRadius { get; set; } = 0.11;
    public Dictionary<string, TouchPointSetting> TouchTargets { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, int> KeyBindings { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>Persisted configuration for Minecraft Java Edition.</summary>
public sealed class JavaSettings
{
    public string PlayerName { get; set; } = "Jugador";
    public int MemoryMb { get; set; } = 4096;
    public string JavaPath { get; set; } = string.Empty;
    public string LastVersionId { get; set; } = string.Empty;
    public string GameDirectory { get; set; } = string.Empty;
}

public sealed class LauncherSettings
{
    public int SchemaVersion { get; set; } = MigrationSchema.CurrentVersion;
    public MigrationMetadata? Migration { get; set; }
    public string Theme { get; set; } = "XD Universe Premium";
    public string Accent { get; set; } = "Violeta Neón";
    public string CustomAccentHex { get; set; } = "#5CE07A";
    public string BackgroundId { get; set; } = "bosque";
    public string? CustomBackgroundPath { get; set; }
    public double UiScale { get; set; } = 1.0;
    public int WindowWidth { get; set; } = 1440;
    public int WindowHeight { get; set; } = 900;
    public bool WindowMaximized { get; set; }
    public bool MinimizeOnLaunch { get; set; } = true;
    public bool CloseOnLaunch { get; set; }
    public bool OnboardingCompleted { get; set; }
    public string OnboardingLanguage { get; set; } = "Español";
    public bool VerifyBeforeLaunch { get; set; } = true;
    public bool AutoCheckUpdates { get; set; } = true;
    public bool RememberMe { get; set; } = true;
    public bool StartWithWindows { get; set; }
    public bool ShowNews { get; set; } = true;
    public string MotionLevel { get; set; } = "Cinematográfico";
    public bool AnimationsEnabled { get; set; } = true;
    public bool RespectSystemMotion { get; set; } = true;
    public bool AmbientEffectsEnabled { get; set; } = true;
    public double AmbientIntensity { get; set; } = 0.75;
    public double TransparencyLevel { get; set; } = 0.85;
    public double BackgroundBlur { get; set; }
    public double BackgroundOverlayIntensity { get; set; } = 0.85;
    public bool NavTransitionsEnabled { get; set; } = true;
    public bool ParticleEffectsEnabled { get; set; } = true;
    public bool HoverEffectsEnabled { get; set; } = true;
    public bool ParallaxEnabled { get; set; } = true;
    public bool CardAnimationsEnabled { get; set; } = true;
    public bool LoadingAnimationsEnabled { get; set; } = true;
    public bool PerformanceMode { get; set; }
    public string LocalProfileName { get; set; } = "Jugador";
    public string? LocalAvatarPath { get; set; }
    public bool UseLocalProfile { get; set; } = true;
    public string MicrosoftClientId { get; set; } = string.Empty;
    public bool AutoRestoreAccount { get; set; } = true;
    public string PreferredChannel { get; set; } = "Retail";
    public DateTimeOffset? LastUpdateCheck { get; set; }
    public TimeSpan UpdateCheckInterval { get; set; } = TimeSpan.FromMinutes(30);
    public bool ShowUpdateNotifications { get; set; } = true;
    public DateTimeOffset LastCheckTime { get; set; } = DateTimeOffset.MinValue;
    public bool AskPlatformOnStartup { get; set; } = true;
    public MobileConnectSettings MobileConnect { get; set; } = new();
    public JavaSettings Java { get; set; } = new();

    [JsonIgnore]
    public string ThemeLabel => Theme;
}

public sealed class SettingsService
{
    private readonly string _settingsFile;
    private readonly object _gate = new();
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip
    };

    public SettingsService(string? settingsFile = null)
    {
        _settingsFile = settingsFile ?? Paths.SettingsFile;
        Settings = Load();
    }

    public LauncherSettings Settings { get; private set; }

    public event Action<LauncherSettings>? Saved;

    public LauncherSettings Load()
    {
        try
        {
            if (!File.Exists(_settingsFile))
                return new LauncherSettings();

            var json = File.ReadAllText(_settingsFile);
            var loaded = JsonSerializer.Deserialize<LauncherSettings>(json, JsonOptions);
            if (loaded is null)
                return new LauncherSettings();

            loaded.WindowWidth = Math.Clamp(loaded.WindowWidth, 1100, 3840);
            loaded.WindowHeight = Math.Clamp(loaded.WindowHeight, 700, 2160);
            loaded.UiScale = Math.Clamp(loaded.UiScale, 0.85, 1.15);
            string[] validBackgrounds =
            [
                "bosque", "aurora", "amanecer", "cueva", "nether", "end", "cerezo",
                "nevado", "ciudad", "nocturno", "magico", "fantastico", "custom"
            ];
            if (!validBackgrounds.Contains(loaded.BackgroundId, StringComparer.OrdinalIgnoreCase))
                loaded.BackgroundId = "bosque";

            loaded.Theme = loaded.Theme switch
            {
                "Dark" => "XD Universe Premium",
                "XD Universe" => "XD Universe Premium",
                "Light" => "Light Premium",
                _ when ThemeManager.ThemeNames.Contains(loaded.Theme, StringComparer.OrdinalIgnoreCase) => loaded.Theme,
                _ => "XD Universe Premium"
            };

            if (string.Equals(loaded.Theme, "XD Universe Premium", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(loaded.Accent, "Verde Neón", StringComparison.OrdinalIgnoreCase))
                loaded.Accent = "Violeta Neón";

            if (!AnimationHelper.MotionLevels.Contains(loaded.MotionLevel, StringComparer.OrdinalIgnoreCase))
                loaded.MotionLevel = "Equilibrado";

            loaded.AmbientIntensity = Math.Clamp(loaded.AmbientIntensity, 0, 1);
            loaded.TransparencyLevel = Math.Clamp(loaded.TransparencyLevel, 0, 1);
            loaded.BackgroundBlur = Math.Clamp(loaded.BackgroundBlur, 0, 8);
            loaded.BackgroundOverlayIntensity = Math.Clamp(loaded.BackgroundOverlayIntensity, 0, 1);
            if (loaded.PerformanceMode)
            {
                loaded.ParticleEffectsEnabled = false;
                loaded.ParallaxEnabled = false;
                loaded.CardAnimationsEnabled = false;
            }
            if (loaded.PreferredChannel is not ("Retail" or "Preview"))
                loaded.PreferredChannel = "Retail";

            loaded.MobileConnect ??= new MobileConnectSettings();
            var mobile = loaded.MobileConnect;
            mobile.Quality = mobile.Quality is ("Native" or "HD" or "FHD") ? mobile.Quality : "HD";
            mobile.MaxFps = Math.Clamp(mobile.MaxFps, 15, 240);
            mobile.TouchTargets ??= new(StringComparer.OrdinalIgnoreCase);
            mobile.KeyBindings ??= new(StringComparer.OrdinalIgnoreCase);

            loaded.Java ??= new JavaSettings();
            loaded.Java.MemoryMb = Math.Clamp(loaded.Java.MemoryMb, 1024, 32768);
            if (string.IsNullOrWhiteSpace(loaded.Java.PlayerName))
                loaded.Java.PlayerName = "Jugador";
            return loaded;
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "No se pudo leer settings.json; se usarán valores predeterminados.");
            return new LauncherSettings();
        }
    }

    public void Save(LauncherSettings? settings = null)
    {
        if (settings is not null)
            Settings = settings;

        try
        {
            lock (_gate)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_settingsFile)!);
                var temp = _settingsFile + ".tmp";
                var json = JsonSerializer.Serialize(Settings, JsonOptions);
                File.WriteAllText(temp, json);
                File.Move(temp, _settingsFile, true);
            }
            Saved?.Invoke(Settings);
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "No se pudo guardar settings.json.");
        }
    }

    public void Reset()
    {
        Settings = new LauncherSettings();
        Save();
    }
}
