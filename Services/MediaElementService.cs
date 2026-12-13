using GamerRadio.Model;
using GamerRadio.ViewModel.Windows;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NAudio.Wave;

namespace GamerRadio.Services;

public enum PlayResult
{
    /// <summary>The song is now playing.</summary>
    Played,
    /// <summary>A newer play request replaced this one before it finished.</summary>
    Superseded,
    /// <summary>The song could not be downloaded or decoded.</summary>
    Failed,
    /// <summary>The song could not be fetched and the user declined to enter an API key.</summary>
    Aborted,
}

public class MediaElementService
{
    private const string SongRepoRawUrl = "https://raw.githubusercontent.com/DerekGooding/SongBackup/master/";
    private const string SongRepoApiUrl = "https://api.github.com/repos/DerekGooding/SongBackup";
    private const int SongHistoryMax = 50;
    private const int RandomSongAttempts = 3;

    private static readonly HttpClient _http = CreateHttpClient();

    private readonly NotificationService _notificationService;
    private readonly PreferencesService _preferencesService;
    private readonly Dictionary<string, BitmapImage> _imageCache = [];

    private Stack<SongImage> _songHistory = [];
    private CancellationTokenSource? _loadCts;
    private int _requestId;
    private bool _isPromptingForKey;
    private float _volume = 1.0f;

    public MediaElementService(DatabaseService databaseService, NotificationService notificationService, PreferencesService preferenceService)
    {
        _notificationService = notificationService;
        _preferencesService = preferenceService;

        Assembly assembly = Assembly.GetExecutingAssembly();
        Dictionary<string, string> resourcesByGame = BuildImageIndex(assembly);
        string fallbackSource = assembly.GetManifestResourceNames().First(name => name.EndsWith(".ComingSoon.jpg", StringComparison.OrdinalIgnoreCase));

        SongImages = databaseService.Read()
            .ConvertAll(song => new SongImage(song, GetCachedImage(song, resourcesByGame, assembly, fallbackSource), false, false));
    }

    public IWavePlayer OutputDevice { get; private set; } = new WaveOutEvent();
    public Mp3FileReader? MP3Reader { get; private set; }

    public List<SongImage> SongImages { get; } = [];

    /// <summary>
    /// Playback volume (0..1). Kept here so it can be re-applied to each new output device.
    /// </summary>
    public float Volume
    {
        get => _volume;
        set
        {
            _volume = Math.Clamp(value, 0f, 1f);
            OutputDevice.Volume = _volume;
        }
    }

    private bool isPlaying;
    public bool IsPlaying
    {
        get => isPlaying; set
        {
            isPlaying = value;
            PlayStatusChange?.Invoke(value, EventArgs.Empty);
        }
    }
    public SongImage CurrentlyPlaying
    {
        get => currentlyPlaying;
        set
        {
            currentlyPlaying = value;
            SongChange?.Invoke(value, EventArgs.Empty);
        }
    }

    private SongImage currentlyPlaying = new();

    public EventHandler? SongChange;

    public EventHandler? PlayStatusChange;

    /// <summary>
    /// Downloads and plays a song. Never throws: failures are reported through the result.
    /// Must be called on the UI thread.
    /// </summary>
    public async Task<PlayResult> PlayMedia(SongImage songImage, bool isPrevious = false)
    {
        // Cancel any download still in flight so a slow, older request can't win the race.
        int requestId = ++_requestId;
        _loadCts?.Cancel();
        _loadCts?.Dispose();
        _loadCts = new CancellationTokenSource();
        CancellationToken token = _loadCts.Token;

        try
        {
            byte[]? bytes = await DownloadSongAsync(songImage.Song.Id, token);
            if (requestId != _requestId)
                return PlayResult.Superseded;
            if (bytes is null)
                return PlayResult.Aborted;

            PlayMp3Bytes(bytes);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            return PlayResult.Superseded;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to play song {songImage.Song.Id}: {ex}");
            return requestId == _requestId ? PlayResult.Failed : PlayResult.Superseded;
        }

        // Only touch history/state once the new song is actually playing.
        if (!isPrevious)
            PushHistory(CurrentlyPlaying);

        CurrentlyPlaying = songImage;
        IsPlaying = true;

        _ = _notificationService.ShowNotificationAsync(songImage.Song.Game, songImage.Song.Title);
        return PlayResult.Played;
    }

    private void PushHistory(SongImage song)
    {
        if (song.Song.Game == "None" || (_songHistory.Count > 0 && _songHistory.Peek() == song))
            return;

        _songHistory.Push(song);
        if (_songHistory.Count > SongHistoryMax)
        {
            // Stack enumerates newest-first; reverse so the newest ends up back on top.
            _songHistory = new Stack<SongImage>(_songHistory.Take(SongHistoryMax).Reverse());
        }
    }

    private void PlayMp3Bytes(byte[] bytes)
    {
        // Decode first so a bad file doesn't stop the song that is currently playing.
        var reader = new Mp3FileReader(new MemoryStream(bytes));

        OutputDevice.PlaybackStopped -= Element_MediaEnded;
        OutputDevice.Stop();
        OutputDevice.Dispose();
        MP3Reader?.Dispose();

        MP3Reader = reader;
        OutputDevice = new WaveOutEvent();
        OutputDevice.Init(MP3Reader);
        OutputDevice.Volume = _volume;
        OutputDevice.Play();
        OutputDevice.PlaybackStopped += Element_MediaEnded;
    }

    private static string BuildSongPath(int songId)
    {
        string id = songId.ToString(CultureInfo.InvariantCulture).PadLeft(4, '0');
        return $"SongBackup/Songs/{id[0]}000/{id}.mp3";
    }

    /// <summary>
    /// Returns the song bytes, or null if access was denied and the user declined to provide a key.
    /// Throws for any other failure.
    /// </summary>
    private async Task<byte[]?> DownloadSongAsync(int songId, CancellationToken token)
    {
        string url = SongRepoRawUrl + Uri.EscapeDataString(BuildSongPath(songId));

        for (int attempt = 0; ; attempt++)
        {
            string apiKey = _preferencesService.LoadAPI();
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            if (apiKey.Length > 0)
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

            using HttpResponseMessage response = await _http.SendAsync(request, token);
            if (response.IsSuccessStatusCode)
                return await response.Content.ReadAsByteArrayAsync(token);

            // Only ask for a new key when the failure is really about access, and only once per song.
            if (attempt == 0 && await IsAccessProblemAsync(response.StatusCode, apiKey, token))
            {
                if (!PromptForApiKey())
                    return null;
                continue;
            }

            response.EnsureSuccessStatusCode();
        }
    }

    private static async Task<bool> IsAccessProblemAsync(HttpStatusCode status, string apiKey, CancellationToken token)
    {
        if (status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            return true;
        if (status != HttpStatusCode.NotFound)
            return false;
        if (apiKey.Length == 0)
            return true;

        // GitHub answers 404 for a private repo the key can't see. Check whether the key can see
        // the repo at all, so a single missing song doesn't trigger the key prompt.
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, SongRepoApiUrl);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            using HttpResponseMessage response = await _http.SendAsync(request, token);
            return !response.IsSuccessStatusCode;
        }
        catch (HttpRequestException)
        {
            return false;
        }
    }

    /// <returns>True if the user entered a key.</returns>
    private bool PromptForApiKey()
    {
        // The dialog runs a nested message loop; don't stack a second prompt from auto-advance.
        if (_isPromptingForKey)
            return false;

        _isPromptingForKey = true;
        try
        {
            var dlg = new InputTextWindow(_preferencesService.LoadAPI());
            if (Application.Current.MainWindow is { IsVisible: true } owner)
                dlg.Owner = owner;

            if (dlg.ShowDialog() != true)
                return false; // Cancel keeps the existing key.

            _preferencesService.SaveAPI(dlg.Result.Trim());
            return true;
        }
        finally
        {
            _isPromptingForKey = false;
        }
    }

    private void Element_MediaEnded(object? sender, StoppedEventArgs e) => PlayRandomSong();

    public void PlayRandomSong() => _ = PlayRandomSongAsync();

    public async Task PlayRandomSongAsync()
    {
        // Retry a few times so one missing/corrupt song doesn't stop the radio.
        for (int attempt = 0; attempt < RandomSongAttempts; attempt++)
        {
            List<SongImage> playable = SongImages.Where(songImage => !songImage.IsIgnored).ToList();
            if (playable.Count == 0)
                break;

            PlayResult result = await PlayMedia(playable[Random.Shared.Next(playable.Count)]);
            if (result != PlayResult.Failed)
                return;
        }

        // Nothing new started; if the previous song has already ended, show the player as stopped.
        if (OutputDevice.PlaybackState == PlaybackState.Stopped && IsPlaying)
            IsPlaying = false;
    }

    public void Pause()
    {
        if (IsPlaying)
        {
            OutputDevice.Pause();
            IsPlaying = false;
        }
        else
        {
            if (CurrentlyPlaying.Song.Game == "None")
            {
                PlayRandomSong();
            }
            else
            {
                OutputDevice.Play();
                IsPlaying = true;
            }
        }
    }

    public void Previous() => _ = PreviousAsync();

    private async Task PreviousAsync()
    {
        if (!_songHistory.TryPeek(out SongImage? previous)) return;

        // Pop only once it actually plays, so a failed download doesn't lose the history entry.
        if (await PlayMedia(previous, true) == PlayResult.Played
            && _songHistory.TryPeek(out SongImage? top) && top == previous)
        {
            _songHistory.Pop();
        }
    }

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient();
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("song-player", "1.0"));
        return client;
    }

    /// <summary>
    /// Maps a normalized game name to the embedded background image resource for it.
    /// </summary>
    private static Dictionary<string, string> BuildImageIndex(Assembly assembly)
    {
        const string folderMarker = ".Backgrounds.";
        Dictionary<string, string> index = new(StringComparer.OrdinalIgnoreCase);

        foreach (string name in assembly.GetManifestResourceNames())
        {
            int start = name.IndexOf(folderMarker, StringComparison.Ordinal);
            if (start < 0 || !name.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase))
                continue;

            string fileName = name[(start + folderMarker.Length)..^".jpg".Length];
            index.TryAdd(NormalizeGameName(fileName), name);
        }

        return index;
    }

    /// <summary>
    /// Strips characters that can't appear in file names and removes accents (Pokémon -> Pokemon)
    /// so database game names line up with image file names.
    /// </summary>
    private static string NormalizeGameName(string name)
    {
        StringBuilder builder = new(name.Length);
        foreach (char c in name.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                continue;
            if (c is ':' or '/' or '\\' or '<' or '>' or '?' or '*' or '"' or '|')
                continue;
            builder.Append(c);
        }
        return builder.ToString().Normalize(NormalizationForm.FormC);
    }

    private ImageSource GetCachedImage(Song song, Dictionary<string, string> resourcesByGame, Assembly assembly, string fallbackSource)
    {
        string resourceName = resourcesByGame.GetValueOrDefault(NormalizeGameName(song.Game), fallbackSource);

        if (_imageCache.TryGetValue(resourceName, out BitmapImage? cachedImage))
            return cachedImage;

        using Stream stream = assembly.GetManifestResourceStream(resourceName)
                           ?? throw new FileNotFoundException($"Resource '{resourceName}' not found in assembly.");

        BitmapImage bitmap = new();
        bitmap.BeginInit();
        bitmap.StreamSource = stream;
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.EndInit();
        bitmap.Freeze();

        _imageCache[resourceName] = bitmap;

        return bitmap;
    }
}
