using GamerRadio.Model;
using GamerRadio.View.Windows;
using System.Diagnostics;
using System.Windows.Media;

namespace GamerRadio.Services;

/// <summary>Shows the song-change popup, following the notification settings.</summary>
public class NotificationService(SettingsService settings)
{
    private readonly SettingsService _settings = settings;
    private NotificationWindow? _current;

    public Task ShowSongAsync(SongImage song)
    {
        AppSettings s = _settings.Current;
        if (!s.NotificationsEnabled || (s.NotifyOnlyWhenMinimized && IsMainWindowInView()))
            return Task.CompletedTask;

        return ShowAsync(song.Song.Game, song.Song.Title, s.NotificationShowArt ? song.Source : null);
    }

    /// <summary>Shows a sample popup regardless of the enabled/minimized settings.</summary>
    public Task ShowTestAsync(SongImage? sample)
        => ShowAsync(
            sample is { IsEmpty: false } ? sample.Song.Game : "RPGGamer Radio",
            sample is { IsEmpty: false } ? sample.Song.Title : "This is how notifications look",
            _settings.Current.NotificationShowArt ? sample?.Source : null);

    private async Task ShowAsync(string title, string message, ImageSource? art)
    {
        try
        {
            // One popup at a time: a quick skip replaces the previous popup instead of stacking.
            _current?.Close();

            var notification = new NotificationWindow(title, message, art);
            _current = notification;
            int milliseconds = (int)(Math.Clamp(_settings.Current.NotificationSeconds, 1, 30) * 1000);
            await notification.ShowNotificationAsync(_settings.Current.NotificationCorner, milliseconds);
        }
        catch (Exception ex)
        {
            // Called fire-and-forget; a failed popup must never take down playback.
            Debug.WriteLine($"Notification failed: {ex}");
        }
    }

    private static bool IsMainWindowInView()
        => Application.Current.MainWindow is { IsVisible: true, WindowState: not WindowState.Minimized };
}
