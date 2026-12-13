namespace GamerRadio.Model;

public enum ThemeMode { System, Light, Dark }

public enum PlaybackMode
{
    ShuffleAll,
    ShuffleFavorites,
    ShuffleGame,
    GameInOrder,
}

public enum SongViewMode { Tiles, List, ByGame }

/// <summary>
/// Everything the app remembers between runs. Serialized to preferences.json.
/// New properties need a sensible default: older files simply won't contain them.
/// </summary>
public class AppSettings
{
    // Appearance
    public ThemeMode Theme { get; set; } = ThemeMode.Dark;

    // Window & tray
    public bool ShowTrayIcon { get; set; } = true;
    public bool MinimizeToTray { get; set; } = true;
    public bool CloseToTray { get; set; }
    public bool StartWithWindows { get; set; }
    public bool StartMinimized { get; set; }

    // Notifications
    public bool NotificationsEnabled { get; set; } = true;
    public int NotificationCorner { get; set; }
    public double NotificationSeconds { get; set; } = 3;
    public bool NotificationShowArt { get; set; } = true;
    public bool NotifyOnlyWhenMinimized { get; set; }

    // Playback
    public float Volume { get; set; } = 0.5f;
    public bool IsMuted { get; set; }
    public PlaybackMode PlaybackMode { get; set; } = PlaybackMode.ShuffleAll;
    public string? ModeGame { get; set; }
    public bool RepeatOne { get; set; }
    public int AvoidRepeatCount { get; set; } = 50;
    public bool PreloadNext { get; set; } = true;
    public double CrossfadeSeconds { get; set; }
    public bool ResumeLastSong { get; set; }
    public bool AutoplayOnLaunch { get; set; }
    public int? LastSongId { get; set; }

    // Library
    public int CacheLimitMb { get; set; } = 500;
    public SongViewMode SongsViewMode { get; set; } = SongViewMode.Tiles;
    public List<int> Favorites { get; set; } = [];
    public List<int> Blocked { get; set; } = [];
    public Dictionary<int, int> PlayCounts { get; set; } = [];

    // Integrations
    public bool DiscordPresence { get; set; }
}
