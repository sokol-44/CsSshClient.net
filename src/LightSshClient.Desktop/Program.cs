using Avalonia;
using LightSshClient.Core.CommandLine;
using LightSshClient.Core.Services;
using LightSshClient.Desktop.Services;
using LightSshClient.Ssh;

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
        // 0.1.3: parse CLI BEFORE any window/DI work. -V and parse errors exit
        // without bootstrapping Avalonia (OpenSSH parity; exit 2 on bad usage).
        if (!CommandLineParser.TryParse(args, out var options, out var error))
        {
            Console.Error.WriteLine(error);
            Console.Error.WriteLine(CommandLineParser.Usage);
            Environment.Exit(2);
            return;
        }

        if (options.ShowVersion)
        {
            Console.WriteLine($"LightSshClient {typeof(Program).Assembly.GetName().Version}");
            return; // exit 0, no window
        }

        // 0.1.2 env bootstrap; CLI -v/-vv/-vvv overrides it when present.
        DiagnosticsBootstrap.ApplyFromEnvironment(
            Environment.GetEnvironmentVariable(DiagnosticsBootstrap.EnvironmentVariable));
        if (options.Verbosity > 0)
        {
            SshDiagnostics.Enable((DiagnosticLevel)options.Verbosity);
        }

        // Hand the parsed target to the composition root (auto-connect tab).
        App.StartupOptions = options;
        // Avalonia's classic lifetime re-parses args and would choke on SSH
        // switches — the CLI is fully handled above, so bootstrap with none.
        BuildAvaloniaApp().StartWithClassicDesktopLifetime([]);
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
