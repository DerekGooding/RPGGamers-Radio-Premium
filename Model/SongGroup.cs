namespace GamerRadio.Model;

/// <summary>A game's songs, shown as one collapsible group on the Songs page.</summary>
public partial class SongGroup(string game, List<SongImage> songs) : ObservableObject
{
    public string Game { get; } = game;

    public List<SongImage> Songs { get; } = songs;

    /// <summary>Jump-bar letter: A–Z, or # for anything else.</summary>
    public string Letter { get; } = LetterFor(game);

    public string CountText => Songs.Count == 1 ? "1 song" : $"{Songs.Count} songs";

    [ObservableProperty]
    private bool _isExpanded;

    public static string LetterFor(string text)
    {
        char first = text.Length > 0 ? char.ToUpperInvariant(text[0]) : '#';
        return first is >= 'A' and <= 'Z' ? first.ToString() : "#";
    }
}
