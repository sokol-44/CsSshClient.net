using Avalonia;
using LightSshClient.Desktop.Services;

namespace LightSshClient.Desktop;

/// <summary>
/// Application entry point and Avalonia bootstrap. The composition root (DI
/// registrations via Microsoft.Extensions.DependencyInjection and root VM
/// wiring) lives in <see cref="App.OnFrameworkInitializationCompleted"/>
/// (see docs/prompt/0.1.0/00-architecture-and-boundaries.md).
/// </summary>
internal sealed class Program
{
    /// <summary>
    /// Process entry point. [STAThread] is required by Avalonia's Windows
    /// platform backend (OLE/clipboard interop).
    /// </summary>
    /// <param name="args">Command-line arguments forwarded to the desktop lifetime.</param>
    [STAThread]
    public static void Main(string[] args)
    {
        // 0.1.2: LIGHTSSH_DEBUG=1|2|3 enables SSH diagnostics before the first
        // connect (CLI -v/-vv/-vvv arrives in 0.1.3 via the same seam).
        DiagnosticsBootstrap.ApplyFromEnvironment(
            Environment.GetEnvironmentVariable(DiagnosticsBootstrap.EnvironmentVariable));
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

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
