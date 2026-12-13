using GamerRadio.Model;
using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;

namespace GamerRadio.Services;

/// <summary>
/// All songs plus the user's per-song state (favorites, blocked, play counts).
/// Every change is written back to settings straight away.
/// </summary>
public class SongLibraryService
{
    private readonly SettingsService _settings;
    private readonly Dictionary<int, SongImage> _byId;

    public SongLibraryService(DatabaseService databaseService, ImageService imageService, SettingsService settings)
    {
        _settings = settings;

        Songs = databaseService.Read()
            .ConvertAll(song => new SongImage(song, () => imageService.GetImage(song.Game)));

        _byId = Songs.GroupBy(s => s.Song.Id).ToDictionary(g => g.Key, g => g.First());

        // IDs saved by older versions may no longer exist in the database: skip them.
        foreach (int id in settings.Current.Favorites.Distinct())
        {
            if (_byId.TryGetValue(id, out SongImage? song))
            {
                song.IsFavorite = true;
                Favorites.Add(song);
            }
        }
        foreach (int id in settings.Current.Blocked)
        {
            if (_byId.TryGetValue(id, out SongImage? song))
                song.IsIgnored = true;
        }
        foreach ((int id, int count) in settings.Current.PlayCounts)
        {
            if (_byId.TryGetValue(id, out SongImage? song))
                song.PlayCount = count;
        }
    }

    public List<SongImage> Songs { get; }

    public ObservableCollection<SongImage> Favorites { get; } = [];

    /// <summary>Raised after favorites or blocked songs change.</summary>
    public event EventHandler? LibraryChanged;

    public SongImage? Find(int id) => _byId.GetValueOrDefault(id);

    public IEnumerable<SongImage> SongsForGame(string game)
        => Songs.Where(s => s.Song.Game == game).OrderBy(s => s.Song.Id);

    public void SetFavorite(SongImage song, bool isFavorite)
    {
        if (song.IsEmpty || song.IsFavorite == isFavorite) return;

        song.IsFavorite = isFavorite;
        if (isFavorite)
            Favorites.Add(song);
        else
            Favorites.Remove(song);
        Persist();
    }

    public void SetBlocked(SongImage song, bool isBlocked)
    {
        if (song.IsEmpty || song.IsIgnored == isBlocked) return;

        song.IsIgnored = isBlocked;
        Persist();
    }

    public void RecordPlay(SongImage song)
    {
        if (song.IsEmpty) return;
        song.PlayCount++;
        Persist(membershipChanged: false); // every song start; don't make lists re-query
    }

    public void ClearFavorites()
    {
        foreach (SongImage song in Favorites.ToList())
            song.IsFavorite = false;
        Favorites.Clear();
        Persist();
    }

    public void UnblockAll()
    {
        foreach (SongImage song in Songs.Where(s => s.IsIgnored))
            song.IsIgnored = false;
        Persist();
    }

    public void Export(string path)
    {
        var data = new LibraryExport(
            Favorites.Select(s => s.Song.Id).ToList(),
            Songs.Where(s => s.IsIgnored).Select(s => s.Song.Id).ToList());
        File.WriteAllText(path, JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true }));
    }

    /// <summary>Merges favorites and blocked songs from an exported file.</summary>
    /// <returns>How many favorites and blocked songs were added.</returns>
    public (int Favorites, int Blocked) Import(string path)
    {
        LibraryExport data = JsonSerializer.Deserialize<LibraryExport>(File.ReadAllText(path))
                             ?? throw new InvalidDataException("The file is empty.");

        int favorites = 0, blocked = 0;
        foreach (SongImage song in (data.Favorites ?? []).Select(Find).OfType<SongImage>().Where(s => !s.IsFavorite))
        {
            song.IsFavorite = true;
            Favorites.Add(song);
            favorites++;
        }
        foreach (SongImage song in (data.Blocked ?? []).Select(Find).OfType<SongImage>().Where(s => !s.IsIgnored))
        {
            song.IsIgnored = true;
            blocked++;
        }

        Persist();
        return (favorites, blocked);
    }

    private void Persist(bool membershipChanged = true)
    {
        AppSettings current = _settings.Current;
        current.Favorites = Favorites.Select(s => s.Song.Id).ToList();
        current.Blocked = Songs.Where(s => s.IsIgnored).Select(s => s.Song.Id).ToList();
        current.PlayCounts = Songs.Where(s => s.PlayCount > 0).ToDictionary(s => s.Song.Id, s => s.PlayCount);
        _settings.Save();

        if (membershipChanged)
            LibraryChanged?.Invoke(this, EventArgs.Empty);
    }

    private sealed record LibraryExport(List<int>? Favorites, List<int>? Blocked);
}
