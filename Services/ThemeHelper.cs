using GamerRadio.Model;
using Wpf.Ui.Appearance;

namespace GamerRadio.Services;

public static class ThemeHelper
{
    /// <summary>Applies the theme; "System" also follows Windows when its theme changes.</summary>
    public static void Apply(ThemeMode mode, Window? window)
    {
        if (window is not null)
            SystemThemeWatcher.UnWatch(window);

        switch (mode)
        {
            case ThemeMode.Light:
                ApplicationThemeManager.Apply(ApplicationTheme.Light);
                break;
            case ThemeMode.Dark:
                ApplicationThemeManager.Apply(ApplicationTheme.Dark);
                break;
            default:
                ApplicationThemeManager.ApplySystemTheme();
                if (window is not null)
                    SystemThemeWatcher.Watch(window);
                break;
        }
    }
}
