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
public sealed class DumpAndExitService : IDisposable
{
    /// <summary>Windows named event used by dev wrappers to request a dump.</summary>
    public const string WindowsEventName = @"Global\CsSshClient_DumpAndExit";

    // SIGUSR1 has no named PosixSignal member; .NET accepts raw Unix signal
    // numbers by casting. Linux = 10, macOS = 30.
    private const int Sigusr1Linux = 10;
    private const int Sigusr1MacOS = 30;

    private readonly SemaphoreSlim _wake = new(0, 1);
    private readonly CancellationTokenSource _cts = new();
    private readonly Func<string> _stageProvider;
    private readonly Action? _onExit;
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
    public DumpAndExitService(Func<string>? stageProvider = null, Action? onExit = null)
    {
        _stageProvider = stageProvider ?? (() => "unknown");
        _onExit = onExit;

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

        _consumer = Task.Run(ConsumeAsync);
        if (_windowsEvent is { } windowsEvent)
        {
            _ = Task.Run(() => WaitForWindowsEvent(windowsEvent));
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
        Request(reason);
    }

    /// <summary>
    /// Writes a state dump to <paramref name="directory"/> and returns its path.
    /// Public for tests; production callers use <see cref="Trigger"/>.
    /// </summary>
    /// <param name="reason">Cause label.</param>
    /// <param name="directory">Destination directory (created when absent).</param>
    /// <param name="stage">Current stage label.</param>
    /// <returns>Absolute path of the written dump file.</returns>
    public static string WriteDump(string reason, string directory, string stage)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory,
            $"dump-{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss-fff}-{Environment.ProcessId}.txt");
        var text = BuildDump(reason, stage);
        File.WriteAllText(path, text, Encoding.UTF8);
        return path;
    }

    /// <summary>Default dump directory: repo-local <c>tools/.dumps</c>, else temp.</summary>
    /// <returns>An absolute directory path.</returns>
    public static string DefaultDumpDirectory()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "CsSshClient.slnx")))
        {
            dir = dir.Parent;
        }
        return dir is null
            ? Path.Combine(Path.GetTempPath(), "cssshclient-dumps")
            : Path.Combine(dir.FullName, "tools", ".dumps");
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
        while (!_cts.IsCancellationRequested)
        {
            if (!handle.WaitOne(500)) continue;
            Request("signal");
            return;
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

        var path = WriteDump(_reason, DefaultDumpDirectory(), SafeStage());
        Console.WriteLine($"dump: {path}");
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

    /// <summary>Builds the dump text from allowlisted metadata + the DebugLog tail.</summary>
    private static string BuildDump(string reason, string stage)
    {
        var process = Process.GetCurrentProcess();
        var sb = new StringBuilder();
        sb.AppendLine("CsSshClient state dump")
            .AppendLine($"timestamp_utc={DateTimeOffset.UtcNow:O}")
            .AppendLine($"reason={Redact(reason)}")
            .AppendLine($"stage={stage}")
            .AppendLine($"pid={Environment.ProcessId}")
            .AppendLine($"version={typeof(DumpAndExitService).Assembly.GetName().Version}")
            .AppendLine($"rid={RuntimeInformation.RuntimeIdentifier}")
            .AppendLine($"os={RuntimeInformation.OSDescription}")
            .AppendLine($"threads_os={process.Threads.Count} processor_count={Environment.ProcessorCount}")
            .AppendLine("--- DebugLog tail (last 100) ---");
        foreach (var line in DebugLog.Tail(100))
        {
            sb.AppendLine(Redact(line));
        }
        return sb.ToString();
    }

    private static readonly Regex PipePathPattern = new(@"\\\\\.\\pipe\\[^\s,;]+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex SecretAssignmentPattern = new(@"(SSH_AUTH_SOCK|passphrase|password)\s*=\s*[^\s;]+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    /// <summary>Strips pipe paths and secret-like assignments from dump text.</summary>
    private static string Redact(string value)
    {
        if (string.IsNullOrEmpty(value)) return value;
        var text = PipePathPattern.Replace(value, @"\\.\pipe\<redacted>");
        return SecretAssignmentPattern.Replace(text, "$1=<redacted>");
    }
}
