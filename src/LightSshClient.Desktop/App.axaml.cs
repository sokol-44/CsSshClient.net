using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using LightSshClient.Core.Interfaces;
using LightSshClient.Core.Services;
using LightSshClient.Desktop.Services;
using LightSshClient.Desktop.ViewModels;
using LightSshClient.Desktop.Views;
using Microsoft.Extensions.DependencyInjection;

namespace LightSshClient.Desktop;

/// <summary>
/// Avalonia application + composition root (docs/prompt/0.1.0/00): builds the DI container
/// (storage singleton, session factory, dialog port, root VM) and shows MainWindow.
/// </summary>
public partial class App : Application
{
    /// <summary>Application-wide service provider (composition root).</summary>
    public static IServiceProvider Services { get; private set; } = null!;

    /// <summary>Loads the XAML-defined styles and resources.</summary>
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    /// <summary>
    /// Creates the DI container and main window once the desktop lifetime is ready.
    /// </summary>
    public override void OnFrameworkInitializationCompleted()
    {
        // Composition root: singletons only — one storage, one dialog service;
        // sessions are created per tab by the factory, not by the container.
        var services = new ServiceCollection();
        services.AddSingleton<ISessionStorage>(_ => new JsonSessionStorage());
        services.AddSingleton<ISessionFactory, SessionFactory>();
        services.AddSingleton<IDialogService, DialogService>();
        services.AddSingleton<MainWindowViewModel>();
        Services = services.BuildServiceProvider();

        // Only the classic desktop lifetime owns a MainWindow; other lifetimes
        // (single-view, headless) manage their own root visuals.
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var rootVm = Services.GetRequiredService<MainWindowViewModel>();
            desktop.MainWindow = new MainWindow { DataContext = rootVm };

            // Dispose all SSH sessions on app exit (read-loop teardown order is
            // handled inside SshNetSession.DisposeAsync).
            desktop.Exit += (_, _) => rootVm.ShutdownAsync().GetAwaiter().GetResult();
        }

        base.OnFrameworkInitializationCompleted();
    }
}