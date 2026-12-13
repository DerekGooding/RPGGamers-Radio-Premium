using GamerRadio.Model;
using GamerRadio.Services;
using GamerRadio.View.Pages;
using Microsoft.Win32;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using Wpf.Ui;
using Wpf.Ui.Abstractions.Controls;
using Wpf.Ui.Controls;

namespace GamerRadio.ViewModel.Pages;

public record CacheOption(int Megabytes, string Label);

public partial class SettingsViewModel : ObservableObject, INavigationAware
{
    private const string RepoUrl = "https://github.com/DerekGooding/RPGGamers-Radio-Premium";

    private readonly SettingsService _settings;
    private readonly PlayerViewModel _playerViewModel;
    private readonly NotificationService _notifications;
    private readonly ApiKeyService _apiKeys;
    private readonly SongSourceService _songSource;
    private readonly SongLibraryService _library;
    private readonly DiscordPresenceService _discord;
    private readonly INavigationService _navigation;
    private readonly SongsViewModel _songsViewModel;

    public SettingsViewModel(
        SettingsService settings,
        PlayerViewModel playerViewModel,
        NotificationService notifications,
        ApiKeyService apiKeys,
        SongSourceService songSource,
        SongLibraryService library,
        DiscordPresenceService discord,
        INavigationService navigation,
        SongsViewModel songsViewModel)
    {
        _settings = settings;
        _playerViewModel = playerViewModel;
        _notifications = notifications;
        _apiKeys = apiKeys;
        _songSource = songSource;
        _library = library;
        _discord = discord;
        _navigation = navigation;
        _songsViewModel = songsViewModel;

        _apiKeys.KeyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(MaskedKey));
            KeyStatus = string.Empty;
        };
        Player.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(PlayerService.Mode))
                OnPropertyChanged(nameof(ModeIndex));
        };
    }

    private AppSettings S => _settings.Current;

    public PlayerService Player => _playerViewModel.Player;

    /// <summary>Raised when any tray/window setting changes; MainWindow re-applies them.</summary>
    public event EventHandler? WindowSettingsChanged;

    public Task OnNavigatedToAsync()
    {
        RefreshCacheSize();
        return Task.CompletedTask;
    }

    public Task OnNavigatedFromAsync() => Task.CompletedTask;

    // ---- Appearance ----

    public bool IsThemeSystem { get => S.Theme == ThemeMode.System; set { if (value) SetTheme(ThemeMode.System); } }
    public bool IsThemeLight { get => S.Theme == ThemeMode.Light; set { if (value) SetTheme(ThemeMode.Light); } }
    public bool IsThemeDark { get => S.Theme == ThemeMode.Dark; set { if (value) SetTheme(ThemeMode.Dark); } }

    private void SetTheme(ThemeMode mode)
    {
        if (S.Theme == mode) return;
        S.Theme = mode;
        _settings.Save();
        ThemeHelper.Apply(mode, Application.Current.MainWindow);
        OnPropertyChanged(nameof(IsThemeSystem));
        OnPropertyChanged(nameof(IsThemeLight));
        OnPropertyChanged(nameof(IsThemeDark));
    }

    // ---- Window & tray ----

    public bool ShowTrayIcon
    {
        get => S.ShowTrayIcon;
        set
        {
            if (!Set(S.ShowTrayIcon, value, v => S.ShowTrayIcon = v)) return;
            WindowSettingsChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public bool MinimizeToTray
    {
        get => S.MinimizeToTray;
        set { if (Set(S.MinimizeToTray, value, v => S.MinimizeToTray = v)) WindowSettingsChanged?.Invoke(this, EventArgs.Empty); }
    }

    public bool CloseToTray
    {
        get => S.CloseToTray;
        set { if (Set(S.CloseToTray, value, v => S.CloseToTray = v)) WindowSettingsChanged?.Invoke(this, EventArgs.Empty); }
    }

    public bool StartWithWindows
    {
        get => S.StartWithWindows;
        set { if (Set(S.StartWithWindows, value, v => S.StartWithWindows = v)) SystemIntegrationService.SetStartWithWindows(value); }
    }

    public bool StartMinimized
    {
        get => S.StartMinimized;
        set => Set(S.StartMinimized, value, v => S.StartMinimized = v);
    }

    // ---- Notifications ----

    public bool NotificationsEnabled
    {
        get => S.NotificationsEnabled;
        set => Set(S.NotificationsEnabled, value, v => S.NotificationsEnabled = v);
    }

    /// <summary>0 top right, 1 top left, 2 bottom right, 3 bottom left (matches NotificationWindow).</summary>
    public int NotificationCorner
    {
        get => S.NotificationCorner;
        set => Set(S.NotificationCorner, value, v => S.NotificationCorner = v);
    }

    public double NotificationSeconds
    {
        get => S.NotificationSeconds;
        set => Set(S.NotificationSeconds, Math.Round(value), v => S.NotificationSeconds = v);
    }

    public bool NotificationShowArt
    {
        get => S.NotificationShowArt;
        set => Set(S.NotificationShowArt, value, v => S.NotificationShowArt = v);
    }

    public bool NotifyOnlyWhenMinimized
    {
        get => S.NotifyOnlyWhenMinimized;
        set => Set(S.NotifyOnlyWhenMinimized, value, v => S.NotifyOnlyWhenMinimized = v);
    }

    [RelayCommand]
    private void TestNotification() => _ = _notifications.ShowTestAsync(Player.HasSong ? Player.CurrentSong : null);

    // ---- Playback ----

    /// <summary>Index into the playback mode list; game modes use the game that's playing.</summary>
    public int ModeIndex
    {
        get => (int)Player.Mode;
        set
        {
            var mode = (PlaybackMode)value;
            if (mode is PlaybackMode.ShuffleGame or PlaybackMode.GameInOrder && !Player.HasSong)
            {
                _playerViewModel.ShowMessage("Play a song first", "Game modes use the game that's playing.", ControlAppearance.Caution);
                OnPropertyChanged();
                return;
            }
            _playerViewModel.SetModeCommand.Execute(mode.ToString());
        }
    }

    public double AvoidRepeatCount
    {
        get => S.AvoidRepeatCount;
        set => Set(S.AvoidRepeatCount, (int)Math.Clamp(value, 0, 500), v => S.AvoidRepeatCount = v);
    }

    public bool PreloadNext
    {
        get => S.PreloadNext;
        set => Set(S.PreloadNext, value, v => S.PreloadNext = v);
    }

    public double CrossfadeSeconds
    {
        get => S.CrossfadeSeconds;
        set => Set(S.CrossfadeSeconds, Math.Round(value), v => S.CrossfadeSeconds = v);
    }

    public bool ResumeLastSong
    {
        get => S.ResumeLastSong;
        set => Set(S.ResumeLastSong, value, v => S.ResumeLastSong = v);
    }

    public bool AutoplayOnLaunch
    {
        get => S.AutoplayOnLaunch;
        set => Set(S.AutoplayOnLaunch, value, v => S.AutoplayOnLaunch = v);
    }

    // ---- Account ----

    public string MaskedKey => _apiKeys.HasKey ? _apiKeys.MaskedKey : "No key saved";

    [ObservableProperty]
    private string _keyStatus = string.Empty;

    [RelayCommand]
    private void ChangeKey() => _apiKeys.Prompt();

    [RelayCommand]
    private async Task TestKeyAsync()
    {
        KeyStatus = "Testing…";
        KeyStatus = await _apiKeys.TestAsync() switch
        {
            ApiKeyStatus.Valid => "Key works.",
            ApiKeyStatus.Invalid => "Key was rejected. It may have expired; ask for a new one.",
            ApiKeyStatus.Missing => "No key saved.",
            _ => "Couldn't reach GitHub. Check your connection.",
        };
    }

    // ---- Library ----

    public IReadOnlyList<CacheOption> CacheOptions { get; } =
    [
        new(0, "Off"),
        new(250, "250 MB"),
        new(500, "500 MB"),
        new(1000, "1 GB"),
        new(2000, "2 GB"),
    ];

    public int CacheLimitMb
    {
        get => S.CacheLimitMb;
        set
        {
            if (!Set(S.CacheLimitMb, value, v => S.CacheLimitMb = v)) return;
            if (value == 0) _songSource.ClearCache();
            else _songSource.TrimCache();
            RefreshCacheSize();
        }
    }

    [ObservableProperty]
    private string _cacheSizeText = string.Empty;

    private void RefreshCacheSize()
        => CacheSizeText = $"Using {_songSource.CacheSizeBytes() / (1024.0 * 1024.0):N0} MB";

    [RelayCommand]
    private void ClearCache()
    {
        _songSource.ClearCache();
        RefreshCacheSize();
    }

    [RelayCommand]
    private void ManageBlocked()
    {
        _songsViewModel.ShowFilter(SongFilter.Blocked);
        _navigation.Navigate(typeof(SongsPage));
    }

    [RelayCommand]
    private void ClearFavorites()
    {
        if (_library.Favorites.Count == 0) return;
        if (Confirm($"Remove all {_library.Favorites.Count} favorites?"))
            _library.ClearFavorites();
    }

    [RelayCommand]
    private void UnblockAll()
    {
        int count = _library.Songs.Count(s => s.IsIgnored);
        if (count > 0 && Confirm($"Unblock all {count} blocked songs?"))
            _library.UnblockAll();
    }

    [RelayCommand]
    private void ExportLibrary()
    {
        var dialog = new SaveFileDialog
        {
            FileName = "RPGGamerRadio-favorites.json",
            Filter = "Favorites file (*.json)|*.json",
        };
        if (dialog.ShowDialog() != true) return;

        try
        {
            _library.Export(dialog.FileName);
            _playerViewModel.ShowMessage("Exported", Path.GetFileName(dialog.FileName), ControlAppearance.Success);
        }
        catch (IOException ex)
        {
            _playerViewModel.ShowMessage("Export failed", ex.Message, ControlAppearance.Danger);
        }
    }

    [RelayCommand]
    private void ImportLibrary()
    {
        var dialog = new OpenFileDialog { Filter = "Favorites file (*.json)|*.json" };
        if (dialog.ShowDialog() != true) return;

        try
        {
            (int favorites, int blocked) = _library.Import(dialog.FileName);
            _playerViewModel.ShowMessage("Imported", $"{favorites} favorites and {blocked} blocked songs added.", ControlAppearance.Success);
        }
        catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException or InvalidDataException)
        {
            _playerViewModel.ShowMessage("Import failed", "That file isn't a favorites export.", ControlAppearance.Danger);
        }
    }

    // ---- Integrations ----

    public bool IsDiscordAvailable => DiscordPresenceService.IsAvailable;

    public bool DiscordPresence
    {
        get => S.DiscordPresence;
        set { if (Set(S.DiscordPresence, value, v => S.DiscordPresence = v)) _discord.Apply(); }
    }

    // ---- About ----

    public string AppVersion => $"RPGGamer Radio {SystemIntegrationService.CurrentVersion}";

    [ObservableProperty]
    private string _updateStatus = string.Empty;

    [RelayCommand]
    private async Task CheckForUpdatesAsync()
    {
        UpdateStatus = "Checking…";
        Version? latest = await SystemIntegrationService.GetLatestVersionAsync();
        if (latest is null)
        {
            UpdateStatus = "Couldn't check for updates. Try again later.";
            return;
        }

        bool newer = Version.TryParse(SystemIntegrationService.CurrentVersion, out Version? current) && latest > current;
        UpdateStatus = newer
            ? $"Version {latest} is available. Restart the app to update."
            : "You're on the latest version.";
    }

    [RelayCommand]
    private static void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Debug.WriteLine($"Opening {url} failed: {ex.Message}");
        }
    }

    public string RepositoryUrl => RepoUrl;

    // ---- Helpers ----

    /// <summary>Updates a setting, saves, and raises PropertyChanged. Returns false if unchanged.</summary>
    private bool Set<T>(T current, T value, Action<T> apply, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(current, value)) return false;
        apply(value);
        _settings.Save();
        OnPropertyChanged(propertyName);
        return true;
    }

    private static bool Confirm(string question)
        => System.Windows.MessageBox.Show(question, "RPGGamer Radio", System.Windows.MessageBoxButton.YesNo, MessageBoxImage.Question)
           == System.Windows.MessageBoxResult.Yes;
}
