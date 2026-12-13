using GamerRadio.Model;
using GamerRadio.Services;
using Wpf.Ui;

namespace GamerRadio.ViewModel.Pages;

/// <summary>Media page: the song that's playing, what's up next, and recently played.</summary>
public partial class DashboardViewModel(PlayerViewModel playerViewModel, PlayerService player, SongLibraryService library, SnackbarService snackbar)
    : SongListViewModelBase(player, library, snackbar)
{
    public PlayerViewModel PlayerViewModel { get; } = playerViewModel;

    public PlayerService Radio => Player;

    [RelayCommand]
    private void RemoveFromQueue(SongImage? song)
    {
        if (song is not null)
            Player.Queue.Remove(song);
    }

    [RelayCommand]
    private void ClearQueue() => Player.Queue.Clear();
}
