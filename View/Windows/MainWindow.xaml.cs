using GamerRadio.Helpers;
using GamerRadio.Model;
using GamerRadio.Services;
using GamerRadio.ViewModel;
using GamerRadio.ViewModel.Pages;
using GamerRadio.ViewModel.Windows;
using System.ComponentModel;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using Wpf.Ui;
using Wpf.Ui.Abstractions;
using Wpf.Ui.Controls;
using Wpf.Ui.Tray.Controls;

namespace GamerRadio.View.Windows;

public partial class MainWindow : INavigationWindow
{
    private readonly NotifyIcon _notifyIcon;
    private readonly PlayerViewModel _player;
    private readonly SettingsService _settings;
    private bool _isExiting;
    private bool _hasNavigated;

    public MainWindowViewModel ViewModel { get; }

    public MainWindow(
        MainWindowViewModel viewModel,
        INavigationViewPageProvider pageService,
        INavigationService navigationService,
        SnackbarService snackbarService,
        PlayerViewModel playerViewModel,
        SettingsViewModel settingsViewModel,
        SettingsService settings)
    {
        ViewModel = viewModel;
        DataContext = this;
        _player = playerViewModel;
        _settings = settings;

        InitializeComponent();

        MiniPlayer.DataContext = playerViewModel;

        SetPageService(pageService);
        navigationService.SetNavigationControl(RootNavigation);
        snackbarService.SetSnackbarPresenter(SnackbarPresenter);

        _notifyIcon = CreateNotifyIcon();
        settingsViewModel.WindowSettingsChanged += (_, _) => ApplyTrayIcon();

        SetupTaskbar();
        _player.PropertyChanged += OnPlayerViewModelChanged;
        _player.Player.PropertyChanged += OnPlayerChanged;

        // The tray icon is never part of the visual tree, so it will not register itself
        // (Wpf.Ui.Tray only auto-registers from OnRender). Register it once the window has a handle.
        SourceInitialized += (_, _) => ApplyTrayIcon();

        // Navigate on first load; when starting hidden in the tray that's the first time it's shown.
        Loaded += (_, _) =>
        {
            if (_hasNavigated) return;
            _hasNavigated = true;
            Navigate(typeof(Pages.DashboardPage));
        };
    }

    #region INavigationWindow methods

    public INavigationView GetNavigation() => RootNavigation;

    public bool Navigate(Type pageType) => RootNavigation.Navigate(pageType);

    public void SetPageService(INavigationViewPageProvider pageService) => RootNavigation.SetPageProviderService(pageService);

    public void SetServiceProvider(IServiceProvider serviceProvider) => RootNavigation.SetServiceProvider(serviceProvider);

    INavigationView INavigationWindow.GetNavigation() => RootNavigation;

    void INavigationWindow.ShowWindow() => ShowWindow();

    public void CloseWindow() => Close();

    #endregion INavigationWindow methods

    /// <summary>Shows the window as the "start minimized" setting asks.</summary>
    public void ShowOnStartup()
    {
        AppSettings s = _settings.Current;
        if (!s.StartMinimized)
        {
            ShowWindow();
            return;
        }

        if (s.ShowTrayIcon && s.MinimizeToTray)
        {
            // Stay hidden in the tray; the handle is still needed for the tray icon.
            new WindowInteropHelper(this).EnsureHandle();
        }
        else
        {
            WindowState = WindowState.Minimized;
            Show();
        }
    }

    private void ShowWindow()
    {
        Show();
        if (WindowState == WindowState.Minimized)
            WindowState = WindowState.Normal;
        Activate();
    }

    // ---- Tray ----

    private NotifyIcon CreateNotifyIcon()
    {
        var icon = new NotifyIcon
        {
            Icon = new BitmapImage(new Uri("pack://application:,,,/Assets/Icons/radio.png")),
            TooltipText = _player.TrayTooltip,
            Menu = new System.Windows.Controls.ContextMenu(),
        };

        icon.BeginInit();
        System.Windows.Controls.ContextMenu menu = icon.Menu!;
        menu.Items.Add(new MenuItem { Header = "Show", Command = new RelayCommand(ShowWindow) });
        menu.Items.Add(new System.Windows.Controls.Separator());
        menu.Items.Add(new MenuItem { Header = "Play / Pause", Command = _player.TogglePlayPauseCommand });
        menu.Items.Add(new MenuItem { Header = "Next", Command = _player.NextCommand });
        menu.Items.Add(new MenuItem { Header = "Previous", Command = _player.PreviousCommand });
        menu.Items.Add(new MenuItem { Header = "Copy now playing", Command = _player.CopyNowPlayingCommand });
        menu.Items.Add(new System.Windows.Controls.Separator());
        menu.Items.Add(new MenuItem { Header = "Exit", Command = new RelayCommand(ExitApplication) });
        // Wpf.Ui.Tray's delegate has mismatched nullability annotations; the handler is correct.
#pragma warning disable CS8622
        icon.LeftDoubleClick += OnTrayDoubleClick;
#pragma warning restore CS8622
        icon.EndInit();
        return icon;
    }

    private void OnTrayDoubleClick(NotifyIcon sender, RoutedEventArgs e) => ShowWindow();

    private void ApplyTrayIcon()
    {
        // Registration needs a window handle; SourceInitialized re-applies the setting once one exists.
        if (new WindowInteropHelper(this).Handle == IntPtr.Zero)
            return;

        bool show = _settings.Current.ShowTrayIcon;
        if (show && !_notifyIcon.IsRegistered)
            _notifyIcon.Register();
        else if (!show && _notifyIcon.IsRegistered)
            _notifyIcon.Unregister();

        // Never leave the window hidden with no tray icon to bring it back.
        if (!_notifyIcon.IsRegistered && !IsVisible)
            ShowWindow();
    }

    private void ExitApplication()
    {
        _isExiting = true;
        Application.Current.Shutdown();
    }

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        // Only hide when the tray icon actually exists, otherwise the app becomes unreachable.
        if (WindowState == WindowState.Minimized && _settings.Current.MinimizeToTray && _notifyIcon.IsRegistered)
            Hide();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_isExiting && _settings.Current.CloseToTray && _notifyIcon.IsRegistered)
        {
            e.Cancel = true;
            Hide();
            return;
        }
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        _notifyIcon.Dispose();
        base.OnClosed(e);

        // Make sure that closing this window will begin the process of closing the application.
        Application.Current.Shutdown();
    }

    // ---- Taskbar ----

    private void SetupTaskbar()
    {
        ThumbPrevious.ImageSource = GlyphImage.Create(GlyphImage.Previous);
        ThumbPrevious.Command = _player.PreviousCommand;
        ThumbPlayPause.ImageSource = GlyphImage.Create(GlyphImage.Play);
        ThumbPlayPause.Command = _player.TogglePlayPauseCommand;
        ThumbNext.ImageSource = GlyphImage.Create(GlyphImage.Next);
        ThumbNext.Command = _player.NextCommand;
        UpdateTaskbarState();
    }

    private void UpdateTaskbarState()
    {
        bool playing = _player.Player.IsPlaying;
        ThumbPlayPause.ImageSource = GlyphImage.Create(playing ? GlyphImage.Pause : GlyphImage.Play);
        ThumbPlayPause.Description = playing ? "Pause" : "Play";
        Taskbar.ProgressState = !_player.Player.HasSong
            ? TaskbarItemProgressState.None
            : playing ? TaskbarItemProgressState.Normal : TaskbarItemProgressState.Paused;
    }

    private void OnPlayerViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PlayerViewModel.Progress))
            Taskbar.ProgressValue = _player.Progress / 100;
        else if (e.PropertyName == nameof(PlayerViewModel.TrayTooltip))
            _notifyIcon.TooltipText = _player.TrayTooltip;
    }

    private void OnPlayerChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(PlayerService.IsPlaying) or nameof(PlayerService.CurrentSong))
            UpdateTaskbarState();
    }
}
