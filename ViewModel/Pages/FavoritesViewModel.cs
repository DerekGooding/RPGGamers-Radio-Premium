using GamerRadio.Model;
using GamerRadio.Services;
using System.Collections.ObjectModel;
using Wpf.Ui;

namespace GamerRadio.ViewModel.Pages;

public partial class FavoritesViewModel(PlayerService player, SongLibraryService library, SnackbarService snackbar)
    : SongListViewModelBase(player, library, snackbar)
{
    public ObservableCollection<SongImage> Favorites => Library.Favorites;

    [RelayCommand]
    private void ShuffleFavorites()
    {
        if (Favorites.Count == 0) return;
        Player.Mode = PlaybackMode.ShuffleFavorites;
        Player.Next();
    }
}
