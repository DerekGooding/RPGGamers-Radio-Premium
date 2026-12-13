using GamerRadio.Model;
using GamerRadio.ViewModel.Pages;
using Wpf.Ui.Abstractions.Controls;

namespace GamerRadio.View.Pages;

public partial class SongsPage : INavigableView<SongsViewModel>
{
    public SongsViewModel ViewModel { get; }

    public SongsPage(SongsViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = this;

        InitializeComponent();
    }

    /// <summary>Scrolls the game list so the first game starting with the clicked letter is at the top.</summary>
    private void JumpToLetter(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: string letter }) return;

        SongGroup? target = ViewModel.Groups.FirstOrDefault(g => g.Letter == letter);
        if (target is null || ViewModel.Groups.Count == 0) return;

        // ScrollIntoView only scrolls as far as needed; going to the end first leaves the target at the top.
        GroupList.ScrollIntoView(ViewModel.Groups[^1]);
        GroupList.UpdateLayout();
        GroupList.ScrollIntoView(target);
    }
}
