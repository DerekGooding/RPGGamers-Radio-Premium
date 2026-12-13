using GamerRadio.ViewModel;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace GamerRadio.View.UserControls;

/// <summary>
/// Player bar docked at the bottom of the main window, visible on every page.
/// DataContext is the shared <see cref="PlayerViewModel"/>.
/// </summary>
public partial class MiniPlayer : UserControl
{
    public MiniPlayer() => InitializeComponent();

    private PlayerViewModel? ViewModel => DataContext as PlayerViewModel;

    // Pause progress updates while the user drags, then seek once on release.
    private void SeekSlider_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e) => ViewModel?.StartSeek();

    private void SeekSlider_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e) => ViewModel?.EndSeek(SeekSlider.Value);

    /// <summary>Opens a button's context menu on left click (mode and "more" menus).</summary>
    private void OpenMenu(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { ContextMenu: { } menu } button)
        {
            menu.PlacementTarget = button;
            menu.Placement = PlacementMode.Top;
            menu.DataContext = DataContext;
            menu.IsOpen = true;
        }
    }
}
