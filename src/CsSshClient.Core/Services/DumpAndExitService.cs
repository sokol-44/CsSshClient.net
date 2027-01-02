using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace CsSshClient.Core.Services;

/// <summary>
/// 0.1.38 T4: process-level dump-and-exit trigger for the "forever running"
/// hang class. Windows listens on a named event, Unix registers SIGUSR1; both
/// wake ONE consumer that writes a state dump and then calls the host's exit
/// callback. Signal handlers do no file I/O — they only set a flag and wake
/// the consumer. Core-only (BCL), so both Desktop and RigProbe can share it.
/// </summary>
public sealed partial class DumpAndExitService : IDisposable
{
    /// <summary>Windows named event used by dev wrappers to request a dump.</summary>
    public const string WindowsEventName = @"Global\CsSshClient_DumpAndExit";
    /// <summary>Exit code used when the watchdog triggers termination.</summary>
    public const int WatchdogExitCode = 10;
    /// <summary>Exit code used when a crash dump triggers termination.</summary>
    public const int CrashDumpExitCode = 11;

    // SIGUSR1 has no named PosixSignal member; .NET accepts raw Unix signal
    // numbers by casting. Linux = 10, macOS = 30.
    private const int Sigusr1Linux = 10;
    private const int Sigusr1MacOS = 30;

    private readonly SemaphoreSlim _wake = new(0, 1);
    private readonly CancellationTokenSource _cts = new();
    private readonly Func<string> _stageProvider;
    private readonly Action? _onExit;
    private readonly string? _configuredDumpDirectory;
    /// <summary>Gets or sets last Exit Code.</summary>
    public static int LastExitCode { get; set; }
    /// <summary>Gets or sets configured Dump Directory.</summary>
    public static string? ConfiguredDumpDirectory { get; set; }
    /// <summary>Gets or sets configured Watchdog Timeout Seconds.</summary>
    public static int ConfiguredWatchdogTimeoutSeconds { get; set; }
    private readonly EventWaitHandle? _windowsEvent;
    private readonly PosixSignalRegistration? _posixRegistration;
    private readonly Task _consumer;
    private string _reason = "signal";
    private int _triggered;
    private bool _disposed;

    /// <summary>
    /// Starts listening immediately. <paramref name="stageProvider"/> supplies
    /// the current human-readable stage; <paramref name="onExit"/> performs the
    /// host-specific graceful shutdown after the dump has been flushed.
    /// </summary>
    /// <param name="stageProvider">Returns the current stage label (no secrets).</param>
    /// <param name="onExit">Called exactly once after a successful dump.</param>
    /// <param name="dumpDirectory">Optional dump output directory override.</param>
    public DumpAndExitService(Func<string>? stageProvider = null, Action? onExit = null, string? dumpDirectory = null)
    {
        _stageProvider = stageProvider ?? (() => "unknown");
        _onExit = onExit;
        _configuredDumpDirectory = string.IsNullOrWhiteSpace(dumpDirectory) ? null : dumpDirectory;
        if (_configuredDumpDirectory is not null) ConfiguredDumpDirectory = _configuredDumpDirectory;

        if (OperatingSystem.IsWindows())
        {
            // Named events are system-wide with the Global\ prefix. A failure
            // here must not prevent the watchdog/crash paths from working.
            try
            {
                _windowsEvent = new EventWaitHandle(false, EventResetMode.AutoReset, WindowsEventName);
            }
            catch (UnauthorizedAccessException)
            {
                DebugLog.Emit(DiagnosticLevel.Basic, "dump listener: named event unavailable (access denied)");
            }
        }
        else if (!OperatingSystem.IsAndroid() && !OperatingSystem.IsIOS() && !OperatingSystem.IsBrowser())
        {
            var signal = (PosixSignal)(OperatingSystem.IsMacOS() || OperatingSystem.IsMacCatalyst()
                ? Sigusr1MacOS
                : Sigusr1Linux);
            try
            {
                _posixRegistration = PosixSignalRegistration.Create(signal, context =>
                {
                    // Signal context: only flag + wake. Cancel SIGUSR1's default
                    // terminate action so the consumer can write the dump.
                    context.Cancel = true;
                    Request("signal");
                });
            }
            catch (PlatformNotSupportedException)
            {
                DebugLog.Emit(DiagnosticLevel.Basic, "dump listener: SIGUSR1 unsupported on this platform");
            }
        }

        _consumer = Task.Run(ConsumeAsync, _cts.Token);
        if (_windowsEvent is { } windowsEvent)
        {
            _ = Task.Run(() => WaitForWindowsEvent(windowsEvent), _cts.Token);
        }
    }

    /// <summary>True when a dump has already been written (or is in progress).</summary>
    public bool Triggered => Volatile.Read(ref _triggered) != 0;

    /// <summary>
    /// Wakes the shared consumer with an explicit reason; used by the watchdog
    /// and crash handlers as well as by signal listeners. Idempotent.
    /// </summary>
    /// <param name="reason">Short cause label: signal | watchdog | crash.</param>
    public void Trigger(string reason)
    {
        if (reason == "watchdog") LastExitCode = WatchdogExitCode;
        Request(reason);
    }

    /// <summary>Trigger.</summary>
    /// <param name="reason">The reason.</param>
    /// <param name="exitCode">The exit code.</param>
    public void Trigger(string reason, int exitCode)
    {
        if (exitCode != 0) LastExitCode = exitCode;
        Request(reason);
    }

    /// <summary>
    /// Writes a state dump to <paramref name="directory"/> and returns its path.
    /// Public for tests; production callers use <see cref="Trigger(string, int)"/>.
    /// </summary>
    /// <param name="reason">Cause label.</param>
    /// <param name="directory">Destination directory (created when absent).</param>
    /// <param name="stage">Current stage label.</param>
    /// <param name="report">Optional exception snapshot (0.1.40); null omits the crash block.</param>
    /// <returns>Absolute path of the written dump file.</returns>
    public static string WriteDump(string reason, string directory, string stage, CrashReport? report = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        Directory.CreateDirectory(directory);
        DiagnosticsFileSecurity.TryRestrictToOwner(directory, isDirectory: true);
        var path = NextDumpPath(directory);
        var text = BuildDump(reason, stage, report);
        File.WriteAllText(path, text, Encoding.UTF8);
        DiagnosticsFileSecurity.TryRestrictToOwner(path, isDirectory: false);
        return path;
    }

    /// <summary>
    /// Timestamped dump path; adds a numeric suffix if two dumps land in the
    /// same millisecond (repeated UI-thread crashes must not overwrite evidence).
    /// </summary>
    private static string NextDumpPath(string directory)
    {
        var stamp = DateTimeOffset.UtcNow.ToString("yyyyMMdd-HHmmss-fff", System.Globalization.CultureInfo.InvariantCulture);
        var basePath = Path.Combine(directory, $"dump-{stamp}-{Environment.ProcessId}");
        var path = basePath + ".txt";
        for (var suffix = 1; File.Exists(path); suffix++)
        {
            path = $"{basePath}-{suffix}.txt";
        }
        return path;
    }

    /// <summary>
    /// 0.1.40 T3: synchronous crash writer used by every managed crash handler
    /// and by <c>--test-crash</c>. Writes the dump inline on the calling thread
    /// (an exiting process cannot wait for a background consumer), refreshes
    /// <c>dump-latest.txt</c>, echoes the paths, and never throws.
    /// </summary>
    /// <param name="reason">Cause label: ui | bg | task | crash | signal | watchdog | test-crash.</param>
    /// <param name="stage">Current stage label (no secrets).</param>
    /// <param name="report">Optional exception snapshot.</param>
    /// <param name="directory">Destination directory; null = <see cref="DefaultDumpDirectory"/>.</param>
    /// <param name="console">Echo target; null = <see cref="Console.Out"/>.</param>
    /// <returns>The dump path, or an empty string when the write failed.</returns>
    public static string TriggerAndWriteNow(string reason, string stage, CrashReport? report = null,
        string? directory = null, TextWriter? console = null)
    {
        try
        {
            var target = directory ?? ConfiguredDumpDirectory ?? DefaultDumpDirectory();
            var path = WriteDump(reason, target, stage, report);

            // Copy the same bytes to dump-latest.txt atomically: readers must
            // never observe a half-written pointer file, and the content must
            // match the dump it points at.
            var latest = Path.Combine(target, "dump-latest.txt");
            var temp = latest + ".tmp";
            File.Copy(path, temp, overwrite: true);
            DiagnosticsFileSecurity.TryRestrictToOwner(temp, isDirectory: false);
            File.Move(temp, latest, overwrite: true);
            DiagnosticsFileSecurity.TryRestrictToOwner(latest, isDirectory: false);

            try
            {
                var writer = console ?? Console.Out;
                writer.WriteLine($"dump: {path}");
                writer.WriteLine($"dump-latest: {latest}");
            }
            catch (IOException)
            {
                // A dead console must not defeat forensics; files are already written.
            }

            return path;
        }
        catch (Exception ex)
        {
            // Crash handlers must not throw: report the failure once and let the
            // caller continue (or let the runtime terminate).
            DebugLog.Emit(DiagnosticLevel.Basic,
                $"dump: write failed ({ex.GetType().Name}: {ex.Message})");
            return string.Empty;
        }
    }

    /// <summary>
    /// Resolves the default dump directory.
    /// Precedence (0.2.6): config override > dev/repo tools/.dumps (repo root detected) > OS user state dir.
    /// Packaged/end-user builds (no repo root) never use tools/.dumps.
    /// Never throws.
    /// </summary>
    /// <returns>An absolute directory path.</returns>
    public static string DefaultDumpDirectory()
    {
        try
        {
            var resolved = DiagnosticsConfigLoader.Load();
            Directory.CreateDirectory(resolved.DumpDirectory);
            return resolved.DumpDirectory;
        }
        catch (Exception ex)
        {
            DebugLog.Emit(DiagnosticLevel.Basic,
                $"dump: default directory unavailable ({ex.GetType().Name})");
        }

        return Path.Combine(Path.GetTempPath(), "cssshclient-dumps");
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _cts.Cancel();
        _posixRegistration?.Dispose();
        _windowsEvent?.Dispose();
        _wake.Dispose();
        _cts.Dispose();
    }

    /// <summary>Sets the reason and wakes the consumer; never throws in a signal handler.</summary>
    private void Request(string reason)
    {
        if (Interlocked.Exchange(ref _triggered, 1) != 0) return;
        _reason = Redact(reason);
        try
        {
            _wake.Release();
        }
        catch (ObjectDisposedException)
        {
            // Service already disposed; nothing left to dump.
        }
        catch (SemaphoreFullException)
        {
            // A second wake is redundant; the first one is already pending.
        }
    }

    /// <summary>Windows listener thread: turn one Set into a consumer wake.</summary>
    private void WaitForWindowsEvent(EventWaitHandle handle)
    {
        try
        {
            while (!_cts.IsCancellationRequested)
            {
                if (!handle.WaitOne(500)) continue;
                Request("signal");
                return;
            }
        }
        catch (ObjectDisposedException)
        {
            // Normal shutdown: Dispose() released the handle while we were waiting.
        }
    }

    /// <summary>Consumes one wake off the signal context and writes the dump.</summary>
    private async Task ConsumeAsync()
    {
        try
        {
            await _wake.WaitAsync(_cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return; // normal shutdown
        }
        catch (ObjectDisposedException)
        {
            return; // normal shutdown
        }

        TriggerAndWriteNow(_reason, SafeStage());
        // An empty path means the write failed and was already logged; the host
        // still exits either way (the trigger already fired).
        _onExit?.Invoke();
    }

    /// <summary>Reads the current stage without letting a provider exception escape.</summary>
    private string SafeStage()
    {
        try
        {
            return Redact(_stageProvider());
        }
        catch (Exception)
        {
            // Forensics must not be defeated by a broken stage provider.
            return "unknown";
        }
    }

    /// <summary>
    /// Optional extra dump sections appended by host layers (Desktop/Ssh) without
    /// adding dependencies to Core. Must never throw.
    /// </summary>
    public static Action<StringBuilder>? ExtraDumpSection { get; set; }

    /// <summary>Builds the dump text from allowlisted metadata + the DebugLog tail.</summary>
    private static string BuildDump(string reason, string stage, CrashReport? report)
    {
        var process = Process.GetCurrentProcess();
        var sb = new StringBuilder();
        sb.AppendLine("CsSshClient state dump")
            .AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"timestamp_utc={DateTimeOffset.UtcNow:O}")
            .AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"reason={Redact(reason)}")
            .AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"stage={Redact(stage)}")
            .AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"pid={Environment.ProcessId}")
            .AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"version={typeof(DumpAndExitService).Assembly.GetName().Version}")
            .AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"rid={RuntimeInformation.RuntimeIdentifier}")
            .AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"os={RuntimeInformation.OSDescription}")
            .AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"architecture={RuntimeInformation.ProcessArchitecture}")
            .AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"command_line={Redact(Environment.CommandLine)}")
            .AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"uptime_s={UptimeSeconds(process):0.###}")
            .AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"working_set_mb={Megabytes(process.WorkingSet64):0.##}")
            .AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"private_mb={Megabytes(process.PrivateMemorySize64):0.##}")
            .AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"gc_total_mb={Megabytes(GC.GetTotalMemory(false)):0.##}")
            .AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"threads_os={process.Threads.Count} processor_count={Environment.ProcessorCount}")
            .AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"threadpool_threads={ThreadPool.ThreadCount} threadpool_pending={ThreadPool.PendingWorkItemCount} threadpool_completed={ThreadPool.CompletedWorkItemCount}");

        if (report is not null)
        {
            sb.AppendLine("crash_type=" + report.ExceptionType)
                .AppendLine("crash_message=" + Redact(report.Message))
                .AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"crash_terminating={report.IsTerminating}")
                .AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"crash_thread_id={report.ThreadId}")
                .AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"crash_thread_name={report.ThreadName}")
                .AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"crash_apartment={report.Apartment}")
                .AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"crash_threadpool={report.IsThreadPoolThread}")
                .AppendLine("--- exception ---")
                .AppendLine(Truncate(Redact(report.FullText), MaxExceptionChars, "exception"));

            if (!string.IsNullOrEmpty(report.CapturedStackTrace))
            {
                sb.AppendLine("--- captured stack ---")
                    .AppendLine(Truncate(Redact(report.CapturedStackTrace), MaxStackChars, "captured stack"));
            }
        }

        try
        {
            ExtraDumpSection?.Invoke(sb);
        }
        catch (Exception ex)
        {
            sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"extra_dump_error={ex.GetType().Name}: {Redact(ex.Message)}");
        }

        sb.AppendLine("--- DebugLog tail (last 1000) ---");
        var tail = new StringBuilder();
        foreach (var line in DebugLog.Tail(1000))
        {
            tail.AppendLine(Redact(line));
        }
        sb.Append(Truncate(tail.ToString(), MaxLogTailChars, "DebugLog tail"));
        return sb.ToString();
    }

    /// <summary>Maximum exception text kept in one dump (0.1.40 bounded-file rule).</summary>
    private const int MaxExceptionChars = 64 * 1024;

    /// <summary>Maximum captured stack kept in one dump.</summary>
    private const int MaxStackChars = 32 * 1024;

    /// <summary>Maximum DebugLog tail kept in one dump.</summary>
    private const int MaxLogTailChars = 128 * 1024;

    /// <summary>Caps a section and appends an explicit truncation marker.</summary>
    private static string Truncate(string text, int maxChars, string label)
        => text.Length <= maxChars
            ? text
            : text[..maxChars] + Environment.NewLine + $"... truncated {label} at {maxChars} chars ...";

    /// <summary>Bytes to megabytes for dump metrics.</summary>
    private static double Megabytes(long bytes) => bytes / (1024.0 * 1024.0);

    /// <summary>Process uptime in seconds; -1 when the start time is unreadable.</summary>
    private static double UptimeSeconds(Process process)
    {
        try
        {
            return Math.Max(0, (DateTime.Now - process.StartTime).TotalSeconds);
        }
        catch (Exception)
        {
            // Access-denied/ exited process: an absent metric beats a failed dump.
            return -1;
        }
    }

    private const int RedactionRegexTimeoutMs = 500;

    [GeneratedRegex(@"\\\\\.\\pipe\\[^\s,;]+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RedactionRegexTimeoutMs)]
    private static partial Regex PipePathPattern();

    [GeneratedRegex(@"(SSH_AUTH_SOCK|passphrase|password)\s*=\s*[^\s;]+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RedactionRegexTimeoutMs)]
    private static partial Regex SecretAssignmentPattern();

    // 0.1.40: redact URL userinfo (user:password@) while keeping the host/port.
    [GeneratedRegex(@"([a-z][a-z0-9+.-]*://)[^/@\s]+@",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RedactionRegexTimeoutMs)]
    private static partial Regex UrlUserInfoPattern();

    /// <summary>Strips pipe paths, secret-like assignments and URL userinfo from dump text.</summary>
    private static string Redact(string value)
    {
        if (string.IsNullOrEmpty(value)) return value;
        var text = PipePathPattern().Replace(value, @"\\.\pipe\<redacted>");
        text = SecretAssignmentPattern().Replace(text, "$1=<redacted>");
        return UrlUserInfoPattern().Replace(text, "$1<redacted>@");
    }
}
