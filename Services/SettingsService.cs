using GamerRadio.Model;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows.Threading;

namespace GamerRadio.Services;

/// <summary>
/// Loads and saves <see cref="AppSettings"/>. Saves are debounced so rapid changes
/// (e.g. dragging the volume slider) produce one write; <see cref="SaveNow"/> flushes on exit.
/// </summary>
public class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _settingsPath;
    private readonly string _legacyPath;
    private readonly DispatcherTimer _saveTimer;

    public SettingsService()
    {
        AppFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RPGGamerRadio");
        _settingsPath = Path.Combine(AppFolder, "preferences.json");
        _legacyPath = Path.Combine(AppFolder, "preferences.csv");

        Current = Load();

        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _saveTimer.Tick += (_, _) => SaveNow();
    }

    public string AppFolder { get; }

    public AppSettings Current { get; }

    /// <summary>Schedules a save shortly after the last change.</summary>
    public void Save()
    {
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    public void SaveNow()
    {
        _saveTimer.Stop();
        try
        {
            Directory.CreateDirectory(AppFolder);
            string temp = _settingsPath + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(Current, JsonOptions));
            File.Move(temp, _settingsPath, overwrite: true);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Saving settings failed: {ex}");
        }
    }

    private AppSettings Load()
    {
        try
        {
            if (File.Exists(_settingsPath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_settingsPath), JsonOptions) ?? new AppSettings();

            if (File.Exists(_legacyPath))
                return LoadLegacy(File.ReadAllLines(_legacyPath));
        }
        catch (Exception ex)
        {
            // A corrupt file shouldn't stop the app from starting; keep a copy for debugging.
            Debug.WriteLine($"Loading settings failed: {ex}");
            TryBackup(_settingsPath);
        }

        return new AppSettings();
    }

    /// <summary>Reads the old key|value preferences.csv from earlier versions.</summary>
    private static AppSettings LoadLegacy(string[] lines)
    {
        AppSettings settings = new();
        foreach (string[] parts in lines.Select(line => line.Split('|')))
        {
            if (parts.Length < 2) continue;
            string value = parts[1];
            switch (parts[0])
            {
                case "MinToTray" when bool.TryParse(value, out bool tray):
                    settings.ShowTrayIcon = tray;
                    settings.MinimizeToTray = tray;
                    break;
                case "NotificationOn" when bool.TryParse(value, out bool on):
                    settings.NotificationsEnabled = on;
                    break;
                case "NotificationCorner" when int.TryParse(value, out int corner):
                    settings.NotificationCorner = corner;
                    break;
                case "Volume" when float.TryParse(value, NumberStyles.Float, CultureInfo.CurrentCulture, out float volume):
                    settings.Volume = volume;
                    break;
                case "Favorites" when int.TryParse(value, out int favorite):
                    settings.Favorites.Add(favorite);
                    break;
                case "Blocked" when int.TryParse(value, out int blocked):
                    settings.Blocked.Add(blocked);
                    break;
            }
        }
        return settings;
    }

    private static void TryBackup(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Copy(path, path + ".bad", overwrite: true);
        }
        catch
        {
            // Best effort only.
        }
    }
}
