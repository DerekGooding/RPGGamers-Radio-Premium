using System.Windows.Media;

namespace GamerRadio.Model;

/// <summary>
/// A song plus its UI state (art, favorite, blocked, playing, play count).
/// </summary>
public partial class SongImage : ObservableObject
{
    private readonly Lazy<ImageSource?> _source;

    public SongImage(Song song, Func<ImageSource?> imageLoader)
    {
        Song = song;
        _source = new Lazy<ImageSource?>(imageLoader);
    }

    /// <summary>Placeholder used before anything has played.</summary>
    public SongImage()
    {
        Song = new Song(0, string.Empty, string.Empty, "Nothing playing");
        _source = new Lazy<ImageSource?>(() => null);
    }

    public Song Song { get; }

    /// <summary>Background art, decoded on first use so startup doesn't load every image.</summary>
    public ImageSource? Source => _source.Value;

    public bool IsEmpty => Song.Id == 0;

    [ObservableProperty]
    private bool _isFavorite;

    [ObservableProperty]
    private bool _isIgnored;

    [ObservableProperty]
    private bool _isPlaying;

    [ObservableProperty]
    private int _playCount;
}
