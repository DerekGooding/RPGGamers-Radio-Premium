using GamerRadio.Model;
using GamerRadio.Services;
using Wpf.Ui;
using Wpf.Ui.Controls;

namespace GamerRadio.ViewModel;

/// <summary>
/// The per-song actions (tile buttons and right-click menu) shared by every page that lists songs.
/// </summary>
public abstract partial class SongListViewModelBase(PlayerService player, SongLibraryService library, SnackbarService snackbar)
    : ObservableObject
{
    protected PlayerService Player { get; } = player;
    protected SongLibraryService Library { get; } = library;
    private readonly SnackbarService _snackbar = snackbar;

    [RelayCommand]
    private void PlayByButton(SongImage? song)
    {
        if (song is not null)
            Player.Play(song);
    }

    [RelayCommand]
    private void PlayNext(SongImage? song)
    {
        if (song is null) return;
        Player.PlayNext(song);
        Show(song, "Plays next", ControlAppearance.Info);
    }

    [RelayCommand]
    private void AddToQueue(SongImage? song)
    {
        if (song is null) return;
        Player.AddToQueue(song);
        Show(song, "Added to queue", ControlAppearance.Info);
    }

    [RelayCommand]
    private void PlayGame(SongImage? song)
    {
        if (song is not null)
            Player.PlayGame(song.Song.Game);
    }

    [RelayCommand]
    private void Favorite(SongImage? song)
    {
        if (song is null) return;
        Library.SetFavorite(song, !song.IsFavorite);
        Show(song, song.IsFavorite ? "Saved to favorites" : "Removed from favorites", ControlAppearance.Success);
    }

    [RelayCommand]
    private void Ignore(SongImage? song)
    {
        if (song is null) return;
        Library.SetBlocked(song, !song.IsIgnored);
        Show(song, song.IsIgnored ? "Blocked" : "Unblocked", ControlAppearance.Caution);
    }

    private void Show(SongImage song, string message, ControlAppearance appearance)
        => _snackbar.Show(song.Song.Title, message, appearance, null, TimeSpan.FromSeconds(1.5));
}
