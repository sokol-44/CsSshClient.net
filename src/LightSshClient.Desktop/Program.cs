using Avalonia;

namespace LightSshClient.Desktop;

/// <summary>
/// Application entry point and Avalonia bootstrap. This project is the
/// composition root: DI registrations (Microsoft.Extensions.DependencyInjection)
/// and root view-model wiring will be added here in Milestone 4
/// (see docs/00-architecture-and-boundaries.md).
/// </summary>
internal sealed class Program
{
    /// <summary>
    /// Process entry point. [STAThread] is required by Avalonia's Windows
    /// platform backend (OLE/clipboard interop).
    /// </summary>
    /// <param name="args">Command-line arguments forwarded to the desktop lifetime.</param>
    [STAThread]
    public static void Main(string[] args) => BuildAvaloniaApp()
        .StartWithClassicDesktopLifetime(args);

    /// <summary>
    /// Builds the Avalonia application. Kept separate from <see cref="Main"/>
    /// because the visual designer and headless tests reuse this method.
    /// </summary>
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
