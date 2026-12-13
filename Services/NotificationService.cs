namespace GamerRadio.Services;

public class NotificationService
{
    private bool isEnabled = true;
    public bool IsEnabled
    {
        get { return isEnabled; }
        set { isEnabled = value; HandleChange?.Invoke(); }
    }

    public async Task ShowNotificationAsync(string title, string message, int duration = 3000)
    {
        if(!IsEnabled) { return; }
        try
        {
            await Application.Current.Dispatcher.Invoke(async () =>
                    {
                        var notification = new View.Windows.NotificationWindow(title, message)
                        {
                            Width = 300,
                            Height = 100
                        };
                        await notification.ShowNotificationAsync(NotificationCorner, duration);
                    });
        }
        catch (Exception ex)
        {
            // Called fire-and-forget; a failed popup must never take down playback.
            System.Diagnostics.Debug.WriteLine($"Notification failed: {ex}");
        }
    }

    public Action? HandleChange;

    public int NotificationCorner { get; set; } = 0;
}