using GamerRadio.View.Windows;
using Microsoft.Extensions.Hosting;
using Wpf.Ui;

namespace GamerRadio.Services;

/// <summary>
/// Managed host of the application: creates and shows the main window on start.
/// </summary>
public class ApplicationHostService(IServiceProvider serviceProvider) : IHostedService
{
    private readonly IServiceProvider _serviceProvider = serviceProvider;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (!Application.Current.Windows.OfType<MainWindow>().Any()
            && _serviceProvider.GetService(typeof(INavigationWindow)) is MainWindow window)
        {
            Application.Current.MainWindow = window;
            window.ShowOnStartup();
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
