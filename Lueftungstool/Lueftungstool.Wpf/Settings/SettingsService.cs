using System.IO;
using System.Text.Json;
using Lueftungstool.Wpf.Persistence;

namespace Lueftungstool.Wpf.Settings;

public static class SettingsService
{
    private static readonly string _path = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Lueftungstool", "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(_path))
            {
                var json = File.ReadAllText(_path);
                var s = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
                // Migrate from legacy DarkMode bool to ThemeMode string
                if (string.IsNullOrEmpty(s.ThemeMode))
                    s.ThemeMode = s.DarkMode ? "dark" : "light";
                return s;
            }
        }
        catch (Exception ex)
        {
            Serilog.Log.Warning(ex, "Einstellungen konnten nicht geladen werden, Standardwerte werden verwendet: {Path}", _path);
        }
        return new AppSettings { ThemeMode = "light" };
    }

    public static void Save(AppSettings settings)
    {
        var json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
        AtomicFile.WriteAllText(_path, json);
    }
}
