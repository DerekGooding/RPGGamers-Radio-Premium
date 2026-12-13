using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;

namespace GamerRadio.Services;

/// <summary>
/// Gets song bytes: from the preload slot, the disk cache, or GitHub (in that order).
/// Downloads are written to a size-limited cache; the least recently played files go first.
/// </summary>
public class SongSourceService
{
    private const string SongRepoRawUrl = "https://raw.githubusercontent.com/DerekGooding/SongBackup/master/";

    private readonly ApiKeyService _apiKeys;
    private readonly SettingsService _settings;
    private readonly object _preloadLock = new();
    private (int Id, Task<byte[]?> Bytes)? _preload;

    public SongSourceService(ApiKeyService apiKeys, SettingsService settings)
    {
        _apiKeys = apiKeys;
        _settings = settings;
        CacheFolder = Path.Combine(settings.AppFolder, "cache");
    }

    public string CacheFolder { get; }

    private bool CacheEnabled => _settings.Current.CacheLimitMb > 0;

    /// <summary>
    /// Returns the song's MP3 bytes, or null if access was denied and no key was entered.
    /// Throws for any other failure (network, missing song).
    /// </summary>
    /// <param name="allowPrompt">Whether an access failure may show the API key dialog.</param>
    public async Task<byte[]?> GetSongAsync(int songId, bool allowPrompt, CancellationToken token)
    {
        Task<byte[]?>? preloaded = null;
        lock (_preloadLock)
        {
            if (_preload is { } p && p.Id == songId)
                preloaded = p.Bytes;
        }
        if (preloaded is not null)
        {
            try
            {
                byte[]? bytes = await preloaded.WaitAsync(token);
                if (bytes is not null)
                    return bytes;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Preload failed; fall through to a normal download (which may prompt for a key).
            }
        }

        return await FetchAsync(songId, allowPrompt, token);
    }

    /// <summary>Disk cache, then download. Never looks at the preload slot.</summary>
    private async Task<byte[]?> FetchAsync(int songId, bool allowPrompt, CancellationToken token)
    {
        if (TryReadCache(songId) is { } cached)
            return cached;

        byte[]? downloaded = await DownloadAsync(songId, allowPrompt, token);
        if (downloaded is not null)
            WriteCache(songId, downloaded);
        return downloaded;
    }

    /// <summary>Starts fetching a song in the background so it can start instantly later.</summary>
    public void Preload(int songId)
    {
        lock (_preloadLock)
        {
            if (_preload?.Id == songId)
                return;
            Task<byte[]?> task = Task.Run(() => FetchAsync(songId, allowPrompt: false, CancellationToken.None));
            // Observe failures here: an unused preload that fails is not an error worth surfacing.
            _ = task.ContinueWith(t => Debug.WriteLine($"Preload of {songId} failed: {t.Exception?.GetBaseException().Message}"),
                                  TaskContinuationOptions.OnlyOnFaulted);
            _preload = (songId, task);
        }
    }

    public long CacheSizeBytes()
    {
        if (!Directory.Exists(CacheFolder)) return 0;
        return new DirectoryInfo(CacheFolder).EnumerateFiles("*.mp3").Sum(f => f.Length);
    }

    public void ClearCache()
    {
        if (!Directory.Exists(CacheFolder)) return;
        foreach (FileInfo file in new DirectoryInfo(CacheFolder).EnumerateFiles("*.mp3"))
        {
            try { file.Delete(); }
            catch (IOException) { /* in use; skip */ }
        }
    }

    /// <summary>Deletes least recently used files until the cache fits its limit.</summary>
    public void TrimCache()
    {
        if (!Directory.Exists(CacheFolder)) return;

        long limit = (long)_settings.Current.CacheLimitMb * 1024 * 1024;
        List<FileInfo> files = [.. new DirectoryInfo(CacheFolder).EnumerateFiles("*.mp3").OrderBy(f => f.LastWriteTimeUtc)];
        long total = files.Sum(f => f.Length);

        foreach (FileInfo file in files)
        {
            if (total <= limit) break;
            try
            {
                total -= file.Length;
                file.Delete();
            }
            catch (IOException) { /* in use; skip */ }
        }
    }

    private string CachePath(int songId) => Path.Combine(CacheFolder, songId.ToString(CultureInfo.InvariantCulture) + ".mp3");

    private byte[]? TryReadCache(int songId)
    {
        if (!CacheEnabled) return null;
        string path = CachePath(songId);
        try
        {
            if (!File.Exists(path)) return null;
            byte[] bytes = File.ReadAllBytes(path);
            // Write time doubles as "last played" for least-recently-used trimming.
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow);
            return bytes;
        }
        catch (IOException)
        {
            return null;
        }
    }

    private void WriteCache(int songId, byte[] bytes)
    {
        if (!CacheEnabled) return;
        try
        {
            Directory.CreateDirectory(CacheFolder);
            File.WriteAllBytes(CachePath(songId), bytes);
            TrimCache();
        }
        catch (IOException ex)
        {
            Debug.WriteLine($"Caching song {songId} failed: {ex.Message}");
        }
    }

    private async Task<byte[]?> DownloadAsync(int songId, bool allowPrompt, CancellationToken token)
    {
        string id = songId.ToString(CultureInfo.InvariantCulture).PadLeft(4, '0');
        string url = SongRepoRawUrl + Uri.EscapeDataString($"SongBackup/Songs/{id[0]}000/{id}.mp3");

        for (int attempt = 0; ; attempt++)
        {
            string apiKey = _apiKeys.Key;
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            if (apiKey.Length > 0)
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

            using HttpResponseMessage response = await Http.Client.SendAsync(request, token);
            if (response.IsSuccessStatusCode)
                return await response.Content.ReadAsByteArrayAsync(token);

            // Only ask for a new key when the failure is really about access, and only once per song.
            if (attempt == 0 && await IsAccessProblemAsync(response.StatusCode, apiKey, token))
            {
                if (!allowPrompt)
                    return null;
                if (!await Application.Current.Dispatcher.InvokeAsync(_apiKeys.Prompt))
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

        // GitHub answers 404 for a private repo the key can't see. Check the key itself,
        // so a single missing song doesn't trigger the key prompt.
        return await ApiKeyService.TestAsync(apiKey, token) is ApiKeyStatus.Missing or ApiKeyStatus.Invalid;
    }
}
