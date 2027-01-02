using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using CsSshClient.Core.CommandLine;
using CsSshClient.Core.Interfaces;
using CsSshClient.Core.Services;
using CsSshClient.Desktop.Services;
using CsSshClient.Desktop.ViewModels;
using CsSshClient.Desktop.Views;
using Microsoft.Extensions.DependencyInjection;
using XtermSharp.Net.Avalonia.Fonts;

namespace CsSshClient.Desktop;

/// <summary>Manual theme override on top of the OS Light/Dark setting.</summary>
public enum AppThemePreference
{
    /// <summary>Follow the operating system theme.</summary>
    System,
    /// <summary>Force the light theme.</summary>
    Light,
    /// <summary>Force the dark theme.</summary>
    Dark
}

/// <summary>
/// Avalonia application + composition root (docs/prompt/0.1.0/00): builds the DI container
/// (storage singleton, session factory, dialog port, root VM) and shows MainWindow.
/// </summary>
public partial class App : Application
{
    /// <summary>Application-wide service provider (composition root).</summary>
    public static IServiceProvider Services { get; private set; } = null!;

    /// <summary>
    /// Parsed CLI invocation (0.1.3), set by Program.Main before bootstrap.
    /// Null in headless tests / designer. The root VM applies it as a
    /// pre-filled (and when complete, auto-connecting) first tab.
    /// </summary>
    public static CommandLineOptions? StartupOptions { get; set; }

    /// <summary>Current manual theme preference (0.2.28).</summary>
    public static AppThemePreference ThemePreference { get; private set; } = AppThemePreference.System;

    /// <summary>
    /// Applies a Light/Dark/System theme preference (0.2.28). System maps to
    /// <see cref="ThemeVariant.Default"/> so Avalonia follows the OS setting.
    /// </summary>
    public static void ApplyTheme(AppThemePreference preference)
    {
        ThemePreference = preference;
        if (Current is not App app)
        {
            return;
        }

        app.RequestedThemeVariant = preference switch
        {
            AppThemePreference.Light => ThemeVariant.Light,
            AppThemePreference.Dark => ThemeVariant.Dark,
            _ => ThemeVariant.Default
        };
    }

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
        // 0.2.0: register bundled fonts from XtermSharp.Net.Avalonia (Task 13).
        FontCatalog.RegisterBundledFonts();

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
            // 0.1.3: apply the CLI target to the first tab (pre-fill; auto-connect
            // when host+user are present). No args → unchanged GUI behavior.
            if (StartupOptions is { } cli)
            {
                rootVm.ApplyStartupOptions(cli);
            }
            desktop.MainWindow = new MainWindow { DataContext = rootVm };

            // 0.1.40 T6: --test-crash runs only after the window exists, the
            // crash handlers are installed and the session log is open.
            if (StartupOptions?.TestCrash is { } testKind)
            {
                CrashDiagnostics.ScheduleTestCrash(testKind);
            }

            // Dispose all SSH sessions on app exit (read-loop teardown order is
            // handled inside SshNetSession.DisposeAsync). Run on thread-pool so
            // awaited continuations cannot deadlock on the UI dispatcher during shutdown.
            desktop.Exit += (_, _) =>
            {
                try
                {
                    // Avalonia's Exit event is synchronous; the bounded wait runs on a
                    // thread-pool task so it cannot deadlock on the UI dispatcher.
#pragma warning disable VSTHRD002
                    Task.Run(() => rootVm.ShutdownAsync()).Wait(TimeSpan.FromSeconds(10));
#pragma warning restore VSTHRD002
                }
                catch (Exception ex)
                {
                    DebugLog.Emit(DiagnosticLevel.Basic, $"shutdown dispose failed ({ex.GetType().Name}): {ex.Message}");
                }
            };
        }

        base.OnFrameworkInitializationCompleted();
    }
}