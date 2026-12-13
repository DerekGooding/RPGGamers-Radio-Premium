using GamerRadio.Model;
using GamerRadio.Services;
using System.ComponentModel;
using System.Windows.Threading;
using Wpf.Ui;
using Wpf.Ui.Controls;

namespace GamerRadio.ViewModel;

/// <summary>
/// Transport controls shared by the mini player, the Media page, the tray and the taskbar.
/// </summary>
public partial class PlayerViewModel : ObservableObject
{
    private readonly SongLibraryService _library;
    private readonly SnackbarService _snackbar;
    private readonly DispatcherTimer _timer;
    private bool _isSeeking;

    public PlayerViewModel(PlayerService player, SongLibraryService library, SnackbarService snackbar)
    {
        Player = player;
        _library = library;
        _snackbar = snackbar;

        Player.PropertyChanged += OnPlayerPropertyChanged;
        Player.PlaybackFailed += (_, song) =>
            ShowMessage(song.Song.Title, "Couldn't load this song, skipping.", ControlAppearance.Caution);

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _timer.Tick += (_, _) => UpdatePosition();
        _timer.Start();
    }

    public PlayerService Player { get; }

    /// <summary>0..100 for the progress slider.</summary>
    [ObservableProperty]
    private double _progress;

    [ObservableProperty]
    private string _positionText = "0:00";

    [ObservableProperty]
    private string _durationText = "0:00";

    public double VolumePercent
    {
        get => Math.Round(Player.Volume * 100);
        set
        {
            Player.Volume = (float)(Math.Clamp(value, 0, 100) / 100);
            if (Player.IsMuted && value > 0)
                Player.IsMuted = false;
        }
    }

    public string ModeText => Player.Mode switch
    {
        PlaybackMode.ShuffleFavorites => "Shuffle favorites",
        PlaybackMode.ShuffleGame => $"Shuffle {Player.ModeGame}",
        PlaybackMode.GameInOrder => $"{Player.ModeGame} in order",
        _ => "Shuffle all",
    };

    public string TrayTooltip => Player.HasSong
        ? $"{Player.CurrentSong.Song.Title} – {Player.CurrentSong.Song.Game}"
        : "RPGGamer Radio";

    // ---- Transport ----

    [RelayCommand]
    private void TogglePlayPause() => Player.TogglePlayPause();

    [RelayCommand]
    private void Next() => Player.Next();

    [RelayCommand]
    private void Previous() => Player.Previous();

    [RelayCommand]
    private void ToggleMute() => Player.IsMuted = !Player.IsMuted;

    [RelayCommand]
    private void ToggleRepeat() => Player.RepeatOne = !Player.RepeatOne;

    public void StartSeek() => _isSeeking = true;

    public void EndSeek(double progress)
    {
        _isSeeking = false;
        Player.Seek(progress / 100);
        UpdatePosition();
    }

    // ---- Current song ----

    [RelayCommand]
    private void ToggleFavorite()
    {
        if (!Player.HasSong) return;
        SongImage song = Player.CurrentSong;
        _library.SetFavorite(song, !song.IsFavorite);
        ShowMessage(song.Song.Title, song.IsFavorite ? "Saved to favorites" : "Removed from favorites", ControlAppearance.Success);
    }

    [RelayCommand]
    private void BlockCurrent()
    {
        if (!Player.HasSong) return;
        SongImage song = Player.CurrentSong;
        _library.SetBlocked(song, true);
        ShowMessage(song.Song.Title, "Blocked. It won't play again unless you unblock it.", ControlAppearance.Caution);
        Player.Next();
    }

    [RelayCommand]
    private void CopyNowPlaying()
    {
        if (!Player.HasSong) return;
        try
        {
            Clipboard.SetText($"{Player.CurrentSong.Song.Title} – {Player.CurrentSong.Song.Game}");
            ShowMessage("Copied", TrayTooltip, ControlAppearance.Info);
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            // Clipboard is busy (another app holds it); not worth an error.
        }
    }

    // ---- Playback mode ----

    [RelayCommand]
    private void SetMode(string mode)
    {
        if (!Enum.TryParse(mode, out PlaybackMode value)) return;

        // Game modes follow the song that's playing now.
        if (value is PlaybackMode.ShuffleGame or PlaybackMode.GameInOrder)
        {
            if (!Player.HasSong) return;
            Player.ModeGame = Player.CurrentSong.Song.Game;
        }
        Player.Mode = value;
    }

    // ---- Sleep timer ----

    [RelayCommand]
    private void SetSleepTimer(string option)
    {
        switch (option)
        {
            case "end":
                Player.SleepAtEndOfSong();
                break;
            case "off":
                Player.CancelSleepTimer();
                break;
            default:
                if (int.TryParse(option, out int minutes))
                    Player.SetSleepTimer(TimeSpan.FromMinutes(minutes));
                break;
        }
    }

    // ---- Helpers ----

    private void UpdatePosition()
    {
        TimeSpan duration = Player.Duration;
        TimeSpan position = Player.Position;
        DurationText = Format(duration);
        PositionText = Format(position);
        if (!_isSeeking)
            Progress = duration.TotalSeconds > 0 ? 100 * position.TotalSeconds / duration.TotalSeconds : 0;
    }

    private static string Format(TimeSpan time)
        => time.TotalHours >= 1 ? time.ToString(@"h\:mm\:ss") : $"{(int)time.TotalMinutes}:{time.Seconds:00}";

    private void OnPlayerPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(PlayerService.Volume):
            case nameof(PlayerService.IsMuted):
                OnPropertyChanged(nameof(VolumePercent));
                break;
            case nameof(PlayerService.Mode):
            case nameof(PlayerService.ModeGame):
                OnPropertyChanged(nameof(ModeText));
                break;
            case nameof(PlayerService.CurrentSong):
                OnPropertyChanged(nameof(TrayTooltip));
                UpdatePosition();
                break;
        }
    }

    public void ShowMessage(string title, string message, ControlAppearance appearance)
        => _snackbar.Show(title, message, appearance, null, TimeSpan.FromSeconds(2));
}
