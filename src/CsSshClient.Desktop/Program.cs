using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using CsSshClient.Core.CommandLine;
using CsSshClient.Core.Services;
using CsSshClient.Desktop.Services;
using CsSshClient.Ssh;

namespace CsSshClient.Desktop;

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
        // 0.1.40 T2: a WinExe starts with no console. Attach first so -V,
        // --help, parse errors and diagnostics are visible when launched from
        // a terminal (best effort; never throws).
        ConsoleAttachment.TryAttach();

        // 0.1.3: parse CLI BEFORE any window/DI work. -V and parse errors exit
        // without bootstrapping Avalonia (OpenSSH parity; exit 2 on bad usage).
        if (!CommandLineParser.TryParse(args, out var options, out var error))
        {
            Console.Error.WriteLine(error);
            Console.Error.WriteLine(CommandLineParser.Usage);
            Environment.Exit(2);
            return;
        }

        // 0.1.40 T1: help wins over every other switch and exits 0.
        if (options.ShowHelp)
        {
            ConsoleAttachment.ShowUsage();
            return;
        }

        if (options.ShowVersion)
        {
            Console.WriteLine($"CsSshClient {typeof(Program).Assembly.GetName().Version}");
            return; // exit 0, no window
        }

        // 0.1.2 env bootstrap; CLI -v/-vv/-vvv overrides it when present.
        // 0.1.40 T4: --foreground implies level 1 (EffectiveVerbosity).
        DiagnosticsBootstrap.ApplyFromEnvironment(
            Environment.GetEnvironmentVariable(DiagnosticsBootstrap.EnvironmentVariable));
        if (options.EffectiveVerbosity > 0)
        {
            SshDiagnostics.Enable((DiagnosticLevel)options.EffectiveVerbosity);
        }

        // 0.2.6: resolve diagnostics config (CLI/env/local/context/default precedence).
        var diag = DiagnosticsConfigLoader.Load(new DiagnosticsConfigOverrides(
            DumpDirectory: options.DumpDir,
            CrashDumpMode: options.CrashDumpMode ?? (options.EffectiveCrashDump ? "managed" : null),
            WatchdogTimeoutSeconds: options.WatchdogTimeout));
        DumpAndExitService.ConfiguredWatchdogTimeoutSeconds = diag.Config.WatchdogTimeoutSeconds;
        if (options.EffectiveLogFile || diag.Config.LogMaxFiles > 0)
        {
            DiagnosticsRetention.PruneOnStartup(diag, DateTimeOffset.UtcNow);
        }

        // 0.1.40 T5: persistent session log BEFORE crash handlers and the
        // dump service so the first crash already has a file to append to.
        LogFileSink? logSink = null;
        TraceLogBridge? traceBridge = null;
        if (options.EffectiveLogFile)
        {
            var logPath = ResolveLogPath(options, diag);
            try
            {
                logSink = new LogFileSink(logPath, diag.Config.LogMaxFileBytes);
                Console.WriteLine($"log: {logPath}");
                var activeDevel = BuildInfo.ActiveDevel ? " activeDevel" : string.Empty;
                DebugLog.Emit(DiagnosticLevel.Basic,
                    $"startup pid={Environment.ProcessId} git={BuildInfo.GitSha}{activeDevel} version={typeof(Program).Assembly.GetName().Version} build_time={BuildInfo.BuildTimeUtc} verbosity={options.EffectiveVerbosity} crashDumpMode={diag.Config.CrashDumpMode} dumpDir={diag.DumpDirectory}");
            }
            catch (Exception ex)
            {
                // Diagnostics are best-effort: an unwritable path must not stop
                // the GUI (bad volume, permissions, invalid characters).
                Console.Error.WriteLine($"log: unavailable ({ex.Message})");
            }
        }

        // 0.2.6 F: bridge Avalonia/Trace logs to DebugLog ring (and file when present), including Release.
        traceBridge = new TraceLogBridge(logSink?.Writer);

        // 0.1.40 T4: every managed crash source writes a synchronous dump
        // (AppDomain, unobserved Task, Avalonia dispatcher). Installed once.
        DumpDiagnostics.Register();
        if (options.EffectiveCrashDump)
        {
            CrashDiagnostics.Install(options);
        }

        // 0.1.38 T4: listen from startup, before any window exists. The callback
        // shuts Avalonia down gracefully only after the dump has been flushed.
        using var dumper = new DumpAndExitService(
            () => RuntimeStage.Current,
            () =>
            {
                if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime lifetime)
                {
                    // Shutdown must run on Avalonia's UI thread; the dump is
                    // already flushed, so a bounded fallback is safe here.
                    Avalonia.Threading.Dispatcher.UIThread.Post(() => lifetime.Shutdown());
                    _ = Task.Run(async () =>
                    {
                        await Task.Delay(2000);
                        Environment.Exit(0);
                    });
                }
                else
                {
                    Environment.Exit(0);
                }
            });

        // 0.1.38 T5 / 0.2.13: startup watchdog uses resolved config (CLI > env > config > default).
        var watchdogSeconds = diag.Config.WatchdogTimeoutSeconds;
        if (watchdogSeconds > 0)
        {
            _ = Task.Run(async () =>
            {
                await Task.Delay(TimeSpan.FromSeconds(watchdogSeconds));
                dumper.Trigger("watchdog");
            });
        }

        // Hand the parsed target to the composition root (auto-connect tab).
        App.StartupOptions = options;
        try
        {
            // Avalonia's classic lifetime re-parses args and would choke on SSH
            // switches — the CLI is fully handled above, so bootstrap with none.
            BuildAvaloniaApp().StartWithClassicDesktopLifetime([]);
        }
        finally
        {
            // Trace first: it writes through the log sink's writer.
            traceBridge?.Dispose();
            logSink?.Dispose();
        }
    }

    /// <summary>
    /// Resolves the session log path once at startup: explicit
    /// <c>--log-file=&lt;path&gt;</c>, or a timestamped file under the dump
    /// directory for the bare switch / implied logging.
    /// </summary>
    private static string ResolveLogPath(CommandLineOptions options, DiagnosticsResolvedConfig diag)
    {
        if (options.LogFile is { } configured && configured != CommandLineOptions.DefaultLogFileMarker)
        {
            return Path.GetFullPath(configured);
        }

        Directory.CreateDirectory(diag.LogDirectory);
        return Path.Combine(diag.LogDirectory,
            $"session-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Environment.ProcessId}.log");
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
