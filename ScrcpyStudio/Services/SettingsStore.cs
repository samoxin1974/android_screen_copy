using System.IO;
using System.Text.Json;
using ScrcpyStudio.Models;

namespace ScrcpyStudio.Services;

/// <summary>Loads and saves user preferences.</summary>
public static class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static string ConfigDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ScrcpyStudio");

    public static string ConfigPath => Path.Combine(ConfigDirectory, "settings.json");

    public static string DefaultRecordFolder
    {
        get
        {
            string videos = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
            if (string.IsNullOrWhiteSpace(videos))
                videos = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Videos");
            return Path.Combine(videos, "Scrcpy Studio");
        }
    }

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(ConfigPath))
            {
                string json = File.ReadAllText(ConfigPath);
                var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                if (settings != null)
                {
                    if (string.IsNullOrWhiteSpace(settings.DefaultQuality)) settings.DefaultQuality = "balanced";
                    if (string.IsNullOrWhiteSpace(settings.LastTask)) settings.LastTask = "mirror";
                    return settings;
                }
            }
        }
        catch
        {
            // A damaged settings file should never stop the app from starting.
        }
        return new AppSettings();
    }

    public static void Save(AppSettings settings)
    {
        try
        {
            Directory.CreateDirectory(ConfigDirectory);
            File.WriteAllText(ConfigPath, JsonSerializer.Serialize(settings, JsonOptions));
        }
        catch
        {
            // Preferences are best-effort only.
        }
    }
}
