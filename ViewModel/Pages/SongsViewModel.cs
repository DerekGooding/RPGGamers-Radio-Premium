using GamerRadio.Model;
using GamerRadio.Services;
using System.Windows.Threading;
using Wpf.Ui;
using Wpf.Ui.Abstractions.Controls;

namespace GamerRadio.ViewModel.Pages;

public enum SongFilter { All, Favorites, Blocked, NotPlayed, MostPlayed }

public record FilterOption(SongFilter Filter, string Label);

public partial class SongsViewModel : SongListViewModelBase, INavigationAware
{
    private readonly SettingsService _settings;
    private readonly DispatcherTimer _searchDebounce;
    private bool _isVisible;

    public SongsViewModel(PlayerService player, SongLibraryService library, SnackbarService snackbar, SettingsService settings)
        : base(player, library, snackbar)
    {
        _settings = settings;
        _viewMode = settings.Current.SongsViewMode;

        // Typing re-filters 4,500 songs; wait for a short pause instead of on every keystroke.
        _searchDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _searchDebounce.Tick += (_, _) =>
        {
            _searchDebounce.Stop();
            Query();
        };

        // Favorites/blocked changes affect the Favorites and Blocked filters.
        Library.LibraryChanged += (_, _) =>
        {
            if (_isVisible && Filter is SongFilter.Favorites or SongFilter.Blocked)
                Query();
        };
    }

    public IReadOnlyList<FilterOption> FilterOptions { get; } =
    [
        new(SongFilter.All, "All"),
        new(SongFilter.Favorites, "Favorites"),
        new(SongFilter.Blocked, "Blocked"),
        new(SongFilter.NotPlayed, "Not played yet"),
        new(SongFilter.MostPlayed, "Most played"),
    ];

    [ObservableProperty]
    private string _search = string.Empty;
    partial void OnSearchChanged(string value)
    {
        _searchDebounce.Stop();
        _searchDebounce.Start();
    }

    [ObservableProperty]
    private SongFilter _filter = SongFilter.All;
    partial void OnFilterChanged(SongFilter value) => Query();

    [ObservableProperty]
    private SongViewMode _viewMode;
    partial void OnViewModeChanged(SongViewMode value)
    {
        _settings.Current.SongsViewMode = value;
        _settings.Save();
        OnPropertyChanged(nameof(IsTiles));
        OnPropertyChanged(nameof(IsList));
        OnPropertyChanged(nameof(IsByGame));
        Query();
    }

    public bool IsTiles { get => ViewMode == SongViewMode.Tiles; set { if (value) ViewMode = SongViewMode.Tiles; } }
    public bool IsList { get => ViewMode == SongViewMode.List; set { if (value) ViewMode = SongViewMode.List; } }
    public bool IsByGame { get => ViewMode == SongViewMode.ByGame; set { if (value) ViewMode = SongViewMode.ByGame; } }

    [ObservableProperty]
    private List<SongImage> _songImages = [];

    [ObservableProperty]
    private List<SongGroup> _groups = [];

    /// <summary>Letters that have at least one game, for the jump bar.</summary>
    [ObservableProperty]
    private List<string> _letters = [];

    [ObservableProperty]
    private string _resultCount = string.Empty;

    public Task OnNavigatedToAsync()
    {
        _isVisible = true;
        Query();
        return Task.CompletedTask;
    }

    public Task OnNavigatedFromAsync()
    {
        _isVisible = false;
        return Task.CompletedTask;
    }

    /// <summary>Opens a filter directly, e.g. "Manage blocked songs" in Settings.</summary>
    public void ShowFilter(SongFilter filter)
    {
        Search = string.Empty;
        Filter = filter;
    }

    [RelayCommand]
    private void ExpandAll(string expand)
    {
        bool value = expand == "true";
        foreach (SongGroup group in Groups)
            group.IsExpanded = value;
    }

    private void Query()
    {
        List<SongImage> results = Results();
        ResultCount = results.Count == 1 ? "1 song" : $"{results.Count:N0} songs";

        if (ViewMode == SongViewMode.ByGame)
        {
            Groups = results
                .GroupBy(s => s.Song.Game)
                .OrderBy(g => g.Key, StringComparer.CurrentCultureIgnoreCase)
                .Select(g => new SongGroup(g.Key, [.. g.OrderBy(s => s.Song.Id)])
                {
                    // Searching usually means looking for something specific: show it.
                    IsExpanded = !string.IsNullOrWhiteSpace(Search),
                })
                .ToList();
            Letters = Groups.Select(g => g.Letter).Distinct().ToList();
            SongImages = [];
        }
        else
        {
            SongImages = results;
            Groups = [];
            Letters = [];
        }
    }

    private List<SongImage> Results()
    {
        IEnumerable<SongImage> songs = Library.Songs;

        if (!string.IsNullOrWhiteSpace(Search))
        {
            string term = Search.Trim();
            songs = songs.Where(s => s.Song.Game.Contains(term, StringComparison.CurrentCultureIgnoreCase)
                                     || s.Song.Title.Contains(term, StringComparison.CurrentCultureIgnoreCase));
        }

        songs = Filter switch
        {
            SongFilter.Favorites => songs.Where(s => s.IsFavorite),
            SongFilter.Blocked => songs.Where(s => s.IsIgnored),
            SongFilter.NotPlayed => songs.Where(s => s.PlayCount == 0),
            SongFilter.MostPlayed => songs.Where(s => s.PlayCount > 0).OrderByDescending(s => s.PlayCount),
            _ => songs,
        };

        return songs.ToList();
    }
}
