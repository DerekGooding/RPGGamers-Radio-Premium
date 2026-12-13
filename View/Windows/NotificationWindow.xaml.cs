using System.Windows.Media;
using System.Windows.Media.Animation;

namespace GamerRadio.View.Windows;

/// <summary>
/// Song-change popup. Fades in, waits, fades out, closes.
/// </summary>
public partial class NotificationWindow : Window
{
    private bool _isFadingOut;
    private bool _fadeCompleted;

    public NotificationWindow(string title, string message, ImageSource? art)
    {
        InitializeComponent();
        TitleTextBlock.Text = title;
        MessageTextBlock.Text = message;
        if (art is not null)
        {
            ArtBrush.ImageSource = art;
            ArtBorder.Visibility = Visibility.Visible;
        }
    }

    public async Task ShowNotificationAsync(int cornerIndex, int duration)
    {
        Rect area = SystemParameters.WorkArea;
        const double margin = 10;
        switch (cornerIndex)
        {
            case 0: // Top right
                Top = area.Top + margin;
                Left = area.Right - Width - margin;
                break;
            case 1: // Top left
                Top = area.Top + margin;
                Left = area.Left + margin;
                break;
            case 2: // Bottom right
                Top = area.Bottom - Height - margin;
                Left = area.Right - Width - margin;
                break;
            default: // Bottom left
                Top = area.Bottom - Height - margin;
                Left = area.Left + margin;
                break;
        }

        Show();

        await Task.Delay(duration);
        Close();
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        // Second pass (after the fade): let it close.
        if (_fadeCompleted)
        {
            base.OnClosing(e);
            return;
        }

        e.Cancel = true;
        if (_isFadingOut) return;
        _isFadingOut = true;

        var fadeOut = new DoubleAnimation
        {
            From = Opacity,
            To = 0,
            Duration = TimeSpan.FromSeconds(0.4),
        };
        fadeOut.Completed += (_, _) =>
        {
            _fadeCompleted = true;
            Close();
        };
        BeginAnimation(OpacityProperty, fadeOut);
    }
}
