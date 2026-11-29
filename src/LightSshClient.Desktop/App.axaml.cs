using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace LightSshClient.Desktop;

/// <summary>
/// Avalonia <see cref="Application"/> subclass; loads <c>App.axaml</c> (FluentTheme,
/// dark variant) and creates the main window. Milestone 4 will replace the
/// placeholder window with MainWindow + DI-resolved MainWindowViewModel.
/// </summary>
public partial class App : Application
{
    /// <summary>Loads the XAML-defined styles and resources.</summary>
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    /// <summary>
    /// Creates the main window once the desktop lifetime is ready.
    /// </summary>
    public override void OnFrameworkInitializationCompleted()
    {
        // Only the classic desktop lifetime owns a MainWindow; other lifetimes
        // (single-view, headless) manage their own root visuals.
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new Avalonia.Controls.Window
            {
                Title = "LightSshClient",
                Width = 960,
                Height = 600
            };
        }

        base.OnFrameworkInitializationCompleted();
    }
}
