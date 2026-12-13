using GamerRadio.Model;
using GamerRadio.Services;
using GamerRadio.View.Pages;
using GamerRadio.View.Windows;
using GamerRadio.ViewModel;
using GamerRadio.ViewModel.Pages;
using GamerRadio.ViewModel.Windows;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System.IO;
using System.Reflection;
using System.Windows.Threading;
using Wpf.Ui;
using Wpf.Ui.Abstractions;

namespace GamerRadio;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App
{
    // The .NET Generic Host provides dependency injection, configuration and logging.
    private static readonly IHost _host = Host
        .CreateDefaultBuilder()
        .ConfigureAppConfiguration(c => c.SetBasePath(Path.GetDirectoryName(Assembly.GetEntryAssembly()!.Location) ?? string.Empty))
        .ConfigureServices((_, services) =>
        {
            services.AddHostedService<ApplicationHostService>();

            // WPF-UI services
            services.AddSingleton<INavigationViewPageProvider, NavigationViewPageProvider>();
            services.AddSingleton<IThemeService, ThemeService>();
            services.AddSingleton<ITaskBarService, TaskBarService>();
            services.AddSingleton<SnackbarService>();
            services.AddSingleton<INavigationService, NavigationService>();

            // App services
            services.AddSingleton<SettingsService>();
            services.AddSingleton<DatabaseService>();
            services.AddSingleton<ImageService>();
            services.AddSingleton<SongLibraryService>();
            services.AddSingleton<ApiKeyService>();
            services.AddSingleton<SongSourceService>();
            services.AddSingleton<NotificationService>();
            services.AddSingleton<PlayerService>();
            services.AddSingleton<MediaControlsService>();
            services.AddSingleton<DiscordPresenceService>();

            // Shell
            services.AddSingleton<INavigationWindow, MainWindow>();
            services.AddSingleton<MainWindowViewModel>();
            services.AddSingleton<PlayerViewModel>();

            // Pages
            services.AddSingleton<DashboardPage>();
            services.AddSingleton<DashboardViewModel>();
            services.AddSingleton<SongsPage>();
            services.AddSingleton<SongsViewModel>();
            services.AddSingleton<FavoritesPage>();
            services.AddSingleton<FavoritesViewModel>();
            services.AddSingleton<SettingsPage>();
            services.AddSingleton<SettingsViewModel>();
            services.AddSingleton<TwitchPage>();
            services.AddSingleton<TwitchViewModel>();
        }).Build();

    private static readonly string LogFilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RPGGamerRadio", "error.log");

    static App()
    {
        // Exceptions from fire-and-forget tasks would otherwise vanish silently.
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            LogException("Unobserved task exception", e.Exception);
            e.SetObserved();
        };
    }

    /// <summary>
    /// Gets registered service.
    /// </summary>
    public static T? GetService<T>()
        where T : class => _host.Services.GetService(typeof(T)) as T;

    private void OnStartup(object sender, StartupEventArgs e)
    {
        SettingsService settings = _host.Services.GetRequiredService<SettingsService>();
        ThemeHelper.Apply(settings.Current.Theme, window: null);

        _host.Start();

        // Watch the system theme once the window exists (only matters for the "System" theme).
        ThemeHelper.Apply(settings.Current.Theme, Current.MainWindow);

        // Created eagerly: they listen to the player rather than being asked for anything.
        _host.Services.GetRequiredService<MediaControlsService>();
        _host.Services.GetRequiredService<DiscordPresenceService>();

        StartPlayback(settings.Current);
    }

    private static void StartPlayback(AppSettings settings)
    {
        PlayerService player = _host.Services.GetRequiredService<PlayerService>();
        SongLibraryService library = _host.Services.GetRequiredService<SongLibraryService>();

        if (settings.ResumeLastSong && settings.LastSongId is int id && library.Find(id) is { IsIgnored: false } last)
            player.Play(last);
        else if (settings.AutoplayOnLaunch)
            player.Next();
    }

    private async void OnExit(object sender, ExitEventArgs e)
    {
        _host.Services.GetRequiredService<SettingsService>().SaveNow();
        _host.Services.GetService<DiscordPresenceService>()?.Dispose();
        _host.Services.GetService<MediaControlsService>()?.Dispose();
        _host.Services.GetService<PlayerService>()?.Dispose();

        await _host.StopAsync();
        _host.Dispose();
    }

    /// <summary>
    /// Occurs when an exception is thrown by an application but not handled.
    /// </summary>
    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        LogException("Unhandled UI exception", e.Exception);
        e.Handled = true;
        MessageBox.Show(
            $"Something went wrong:\n\n{e.Exception.Message}\n\nDetails were written to {LogFilePath}",
            "RPGGamer Radio",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
    }

    private static void LogException(string context, Exception exception)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogFilePath)!);
            File.AppendAllText(LogFilePath, $"[{DateTime.Now:O}] {context}{Environment.NewLine}{exception}{Environment.NewLine}{Environment.NewLine}");
        }
        catch
        {
            // Logging must never throw.
        }
    }
}
