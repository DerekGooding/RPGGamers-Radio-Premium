using GamerRadio.Model;
using GamerRadio.Services.Audio;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows.Threading;

namespace GamerRadio.Services;

public enum PlayResult
{
    /// <summary>The song is now playing.</summary>
    Played,
    /// <summary>A newer play request replaced this one before it finished.</summary>
    Superseded,
    /// <summary>The song could not be downloaded or decoded.</summary>
    Failed,
    /// <summary>Access was denied and the user declined to enter an API key.</summary>
    Aborted,
}

public enum SleepTimerMode { Off, Timed, EndOfSong }

/// <summary>
/// The radio: what's playing, what plays next (queue, then the playback mode), history,
/// preloading, crossfade and the sleep timer. All members are used on the UI thread.
/// </summary>
public sealed partial class PlayerService : ObservableObject, IDisposable
{
    private const int HistoryMax = 50;
    private const int RecentlyPlayedMax = 20;
    private const int NextSongAttempts = 3;
    private static readonly TimeSpan RestartThreshold = TimeSpan.FromSeconds(3);

    private readonly AudioEngine _engine;
    private readonly SongLibraryService _library;
    private readonly SongSourceService _source;
    private readonly SettingsService _settings;
    private readonly NotificationService _notifications;
    private readonly DispatcherTimer _sleepTimer;

    private readonly LinkedList<SongImage> _history = new();
    private readonly LinkedList<int> _recentIds = new();
    private CancellationTokenSource? _loadCts;
    private int _requestId;
    private SongImage? _plannedNext;
    private byte[]? _currentBytes;
    private Track? _advancingFrom;

    public PlayerService(SongLibraryService library, SongSourceService source, SettingsService settings, NotificationService notifications)
    {
        _library = library;
        _source = source;
        _settings = settings;
        _notifications = notifications;

        _engine = new AudioEngine(Dispatcher.CurrentDispatcher);
        _engine.TrackEnded += OnTrackEnded;
        _engine.TrackNearEnd += OnTrackNearEnd;

        AppSettings s = settings.Current;
        _volume = Math.Clamp(s.Volume, 0f, 1f);
        _isMuted = s.IsMuted;
        _mode = s.PlaybackMode;
        _modeGame = s.ModeGame;
        _repeatOne = s.RepeatOne;
        ApplyVolume();

        _sleepTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _sleepTimer.Tick += (_, _) => SleepTick();

        Queue.CollectionChanged += (_, _) => RefreshUpNext();
        _library.LibraryChanged += (_, _) => RefreshUpNext();
    }

    // ---- State ----

    [ObservableProperty]
    private SongImage _currentSong = new();

    [ObservableProperty]
    private bool _isPlaying;

    /// <summary>True while a song the user asked for is downloading.</summary>
    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private float _volume;

    [ObservableProperty]
    private bool _isMuted;

    [ObservableProperty]
    private PlaybackMode _mode;

    /// <summary>The game used by the game-based playback modes.</summary>
    [ObservableProperty]
    private string? _modeGame;

    [ObservableProperty]
    private bool _repeatOne;

    /// <summary>The song that will play next (queue first, then the playback mode).</summary>
    [ObservableProperty]
    private SongImage? _upNext;

    [ObservableProperty]
    private SleepTimerMode _sleepMode;

    [ObservableProperty]
    private string _sleepStatus = string.Empty;

    private DateTime _sleepEndsAt;

    public ObservableCollection<SongImage> Queue { get; } = [];

    /// <summary>Newest first.</summary>
    public ObservableCollection<SongImage> RecentlyPlayed { get; } = [];

    public bool HasSong => !CurrentSong.IsEmpty;

    public TimeSpan Position => _engine.Current?.Position ?? TimeSpan.Zero;

    public TimeSpan Duration => _engine.Current?.Duration ?? TimeSpan.Zero;

    /// <summary>A song failed to load; the UI shows a message.</summary>
    public event EventHandler<SongImage>? PlaybackFailed;

    // ---- Transport ----

    /// <summary>Plays a specific song now. Never throws.</summary>
    public Task<PlayResult> PlayAsync(SongImage song) => PlayCoreAsync(song, addToHistory: true, crossfade: 0);

    public void Play(SongImage song) => _ = PlayAsync(song);

    public void TogglePlayPause()
    {
        if (!HasSong || _engine.Current is null)
        {
            if (HasSong)
                Play(CurrentSong); // the last song ended with nothing after it
            else
                Next();
            return;
        }

        if (IsPlaying)
        {
            _engine.Pause();
            IsPlaying = false;
        }
        else
        {
            _engine.Resume();
            IsPlaying = true;
        }
    }

    public void Next() => _ = AdvanceAsync(crossfade: 0, userInitiated: true);

    public void Previous() => _ = PreviousAsync();

    public void Seek(double fraction)
    {
        if (_engine.Current is { } track)
            track.Position = TimeSpan.FromSeconds(Math.Clamp(fraction, 0, 1) * track.Duration.TotalSeconds);
    }

    /// <summary>Puts a song at the front of the queue.</summary>
    public void PlayNext(SongImage song)
    {
        Queue.Remove(song);
        Queue.Insert(0, song);
    }

    public void AddToQueue(SongImage song)
    {
        if (!Queue.Contains(song))
            Queue.Add(song);
    }

    /// <summary>Plays a game's soundtrack in order, starting with its first song.</summary>
    public void PlayGame(string game)
    {
        ModeGame = game;
        Mode = PlaybackMode.GameInOrder;
        SongImage? first = _library.SongsForGame(game).FirstOrDefault(s => !s.IsIgnored);
        if (first is not null)
            Play(first);
    }

    // ---- Sleep timer ----

    public void SetSleepTimer(TimeSpan? duration)
    {
        if (duration is { } d)
        {
            _sleepEndsAt = DateTime.Now + d;
            SleepMode = SleepTimerMode.Timed;
            _sleepTimer.Start();
            SleepTick();
        }
        else
        {
            CancelSleepTimer();
        }
    }

    public void SleepAtEndOfSong()
    {
        _sleepTimer.Stop();
        SleepMode = SleepTimerMode.EndOfSong;
        SleepStatus = "Stopping after this song";
    }

    public void CancelSleepTimer()
    {
        _sleepTimer.Stop();
        SleepMode = SleepTimerMode.Off;
        SleepStatus = string.Empty;
    }

    private void SleepTick()
    {
        TimeSpan remaining = _sleepEndsAt - DateTime.Now;
        if (remaining <= TimeSpan.Zero)
        {
            CancelSleepTimer();
            if (IsPlaying)
                TogglePlayPause();
            return;
        }
        SleepStatus = $"Sleeping in {(int)remaining.TotalMinutes}:{remaining.Seconds:00}";
    }

    // ---- Core ----

    private async Task<PlayResult> PlayCoreAsync(SongImage song, bool addToHistory, double crossfade)
    {
        // Cancel any download still in flight so a slow, older request can't win the race.
        int requestId = ++_requestId;
        _loadCts?.Cancel();
        _loadCts?.Dispose();
        _loadCts = new CancellationTokenSource();
        CancellationToken token = _loadCts.Token;

        IsLoading = true;
        try
        {
            byte[]? bytes = await _source.GetSongAsync(song.Song.Id, allowPrompt: true, token);
            if (requestId != _requestId)
                return PlayResult.Superseded;
            if (bytes is null)
                return PlayResult.Aborted;

            _engine.Play(bytes, song, crossfade, NearEndSeconds);
            _currentBytes = bytes;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            return PlayResult.Superseded;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to play song {song.Song.Id}: {ex}");
            if (requestId != _requestId)
                return PlayResult.Superseded;
            PlaybackFailed?.Invoke(this, song);
            return PlayResult.Failed;
        }
        finally
        {
            if (requestId == _requestId)
                IsLoading = false;
        }

        OnSongStarted(song, addToHistory);
        return PlayResult.Played;
    }

    private void OnSongStarted(SongImage song, bool addToHistory)
    {
        _plannedNext = null;
        SongImage previous = CurrentSong;
        if (addToHistory && !previous.IsEmpty && previous != song)
        {
            _history.AddFirst(previous);
            if (_history.Count > HistoryMax)
                _history.RemoveLast();
        }

        previous.IsPlaying = false;
        song.IsPlaying = true;
        CurrentSong = song;
        IsPlaying = true;

        RecentlyPlayed.Remove(song);
        RecentlyPlayed.Insert(0, song);
        while (RecentlyPlayed.Count > RecentlyPlayedMax)
            RecentlyPlayed.RemoveAt(RecentlyPlayed.Count - 1);

        _recentIds.AddFirst(song.Song.Id);
        while (_recentIds.Count > Math.Max(0, _settings.Current.AvoidRepeatCount))
            _recentIds.RemoveLast();

        _library.RecordPlay(song);
        _settings.Current.LastSongId = song.Song.Id;
        _settings.Save();

        RefreshUpNext();

        _ = _notifications.ShowSongAsync(song);
    }

    /// <summary>Moves on to the next song: queue first, then the playback mode.</summary>
    private async Task AdvanceAsync(double crossfade, bool userInitiated)
    {
        if (RepeatOne && !userInitiated && HasSong && _currentBytes is { } bytes)
        {
            try
            {
                _engine.Play(bytes, CurrentSong, crossfade, NearEndSeconds);
                OnSongStarted(CurrentSong, addToHistory: false);
                return;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Repeat failed: {ex}");
            }
        }

        // Retry a few times so one missing/corrupt song doesn't stop the radio.
        for (int attempt = 0; attempt < NextSongAttempts; attempt++)
        {
            SongImage? next = TakeNext();
            if (next is null)
                break;

            PlayResult result = await PlayCoreAsync(next, addToHistory: true, crossfade);
            if (result != PlayResult.Failed)
                return;

            _plannedNext = null;
        }

        // Nothing new started; if the previous song has already ended, show the player as stopped.
        if (_engine.Current is null || _engine.Current.IsFadingOut)
            IsPlaying = false;
    }

    private async Task PreviousAsync()
    {
        // Like most players: Previous restarts the song unless it has only just begun.
        if (_engine.Current is { } track && track.Position > RestartThreshold)
        {
            track.Position = TimeSpan.Zero;
            return;
        }

        if (_history.First is not { } node) return;
        SongImage previous = node.Value;

        // Remove only once it actually plays, so a failed download doesn't lose the entry.
        if (await PlayCoreAsync(previous, addToHistory: false, crossfade: 0) == PlayResult.Played
            && _history.First?.Value == previous)
        {
            _history.RemoveFirst();
        }
    }

    private double NearEndSeconds => _settings.Current.CrossfadeSeconds;

    private void OnTrackNearEnd(object? sender, Track track)
    {
        // Crossfade: start the next song while this one is still playing.
        if (track != _engine.Current || _advancingFrom == track || SleepMode == SleepTimerMode.EndOfSong)
            return;

        _advancingFrom = track;
        _ = AdvanceAsync(_settings.Current.CrossfadeSeconds, userInitiated: false);
    }

    private void OnTrackEnded(object? sender, Track track)
    {
        // Ignore tracks that were replaced (faded out) or already handed over by a crossfade.
        if (track != _engine.Current)
            return;

        if (SleepMode == SleepTimerMode.EndOfSong)
        {
            CancelSleepTimer();
            _engine.Stop();
            IsPlaying = false;
            return;
        }

        if (_advancingFrom == track)
            return;

        _advancingFrom = track;
        _ = AdvanceAsync(crossfade: 0, userInitiated: false);
    }

    // ---- Choosing the next song ----

    private SongImage? TakeNext()
    {
        if (Queue.Count > 0)
        {
            SongImage queued = Queue[0];
            Queue.RemoveAt(0);
            return queued;
        }

        if (_plannedNext is { } planned && IsCandidate(planned))
            return planned;

        return PickFromMode();
    }

    private void RefreshUpNext()
    {
        if (_plannedNext is null || !IsCandidate(_plannedNext))
            _plannedNext = PickFromMode();

        UpNext = Queue.FirstOrDefault() ?? _plannedNext;

        if (UpNext is { } next && _settings.Current.PreloadNext)
            _source.Preload(next.Song.Id);
    }

    private string? EffectiveModeGame => ModeGame ?? (HasSong ? CurrentSong.Song.Game : null);

    private bool IsCandidate(SongImage song)
    {
        if (song.IsIgnored) return false;
        return Mode switch
        {
            PlaybackMode.ShuffleFavorites => song.IsFavorite || !_library.Favorites.Any(f => !f.IsIgnored),
            PlaybackMode.ShuffleGame or PlaybackMode.GameInOrder => song.Song.Game == EffectiveModeGame,
            _ => true,
        };
    }

    private SongImage? PickFromMode()
    {
        if (Mode == PlaybackMode.GameInOrder && EffectiveModeGame is { } game)
        {
            List<SongImage> tracks = _library.SongsForGame(game).Where(s => !s.IsIgnored).ToList();
            if (tracks.Count > 0)
            {
                int index = tracks.IndexOf(CurrentSong);
                return tracks[(index + 1) % tracks.Count]; // wraps to the first track at the end
            }
        }

        IEnumerable<SongImage> pool = Mode switch
        {
            PlaybackMode.ShuffleFavorites => _library.Favorites,
            PlaybackMode.ShuffleGame when EffectiveModeGame is { } g => _library.SongsForGame(g),
            _ => _library.Songs,
        };

        List<SongImage> playable = pool.Where(s => !s.IsIgnored).ToList();
        if (playable.Count == 0 && Mode != PlaybackMode.ShuffleAll)
            playable = _library.Songs.Where(s => !s.IsIgnored).ToList(); // mode has nothing left: fall back
        if (playable.Count == 0)
            return null;

        // Avoid the current song and recent ones when there's anything else to choose.
        HashSet<int> recent = [.. _recentIds];
        List<SongImage> fresh = playable.Where(s => s != CurrentSong && !recent.Contains(s.Song.Id)).ToList();
        if (fresh.Count == 0)
            fresh = playable.Where(s => s != CurrentSong).ToList();
        if (fresh.Count == 0)
            fresh = playable;

        return fresh[Random.Shared.Next(fresh.Count)];
    }

    // ---- Property hooks ----

    partial void OnVolumeChanged(float value)
    {
        _settings.Current.Volume = value;
        _settings.Save();
        ApplyVolume();
    }

    partial void OnIsMutedChanged(bool value)
    {
        _settings.Current.IsMuted = value;
        _settings.Save();
        ApplyVolume();
    }

    partial void OnModeChanged(PlaybackMode value)
    {
        _settings.Current.PlaybackMode = value;
        _settings.Save();
        _plannedNext = null;
        RefreshUpNext();
    }

    partial void OnModeGameChanged(string? value)
    {
        _settings.Current.ModeGame = value;
        _settings.Save();
        _plannedNext = null;
        RefreshUpNext();
    }

    partial void OnRepeatOneChanged(bool value)
    {
        _settings.Current.RepeatOne = value;
        _settings.Save();
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName == nameof(CurrentSong))
            OnPropertyChanged(nameof(HasSong));
    }

    private void ApplyVolume() => _engine.Volume = IsMuted ? 0f : Volume;

    public void Dispose()
    {
        _loadCts?.Cancel();
        _engine.Dispose();
    }
}
