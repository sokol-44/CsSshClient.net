using System.Diagnostics;
using Avalonia.Threading;
using CsSshClient.Core.CommandLine;
using CsSshClient.Core.Services;

namespace CsSshClient.Desktop.Services;

/// <summary>
/// 0.1.40 T4: installs every managed crash hook that can still run code before
/// the process dies. Each hook writes a synchronous, informative dump via
/// <see cref="DumpAndExitService.TriggerAndWriteNow"/>; none of them throws
/// (a crash handler that throws loses its own evidence). Handlers are
/// idempotent so repeated <see cref="Install"/> calls cannot double-report.
/// </summary>
public static class CrashDiagnostics
{
    /// <summary>Minimum spacing between unobserved-task dumps (storm guard).</summary>
    private const long TaskDumpIntervalMs = 10_000;

    private static readonly Lock Gate = new();
    private static bool _installed;
    private static long _lastTaskDumpTicks;
    private static int _suppressedTaskDumps;

    /// <summary>
    /// Registers AppDomain, unobserved-task, Avalonia-dispatcher and process-exit
    /// handlers once. Returns false when already installed.
    /// </summary>
    /// <param name="options">Parsed invocation (recorded in the startup log line).</param>
    /// <returns>True when this call installed the handlers.</returns>
    public static bool Install(CommandLineOptions options)
    {
        lock (Gate)
        {
            if (_installed) return false;
            _installed = true;
        }

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            // The runtime terminates after this handler: the dump must be written
            // synchronously here, not queued. No Environment.Exit — it is already
            // on the way out and an exit call could skip the runtime's own flush.
            var exception = e.ExceptionObject as Exception
                ?? new InvalidOperationException(e.ExceptionObject?.ToString() ?? "unknown unhandled error");
            Report("crash", exception, e.IsTerminating);
        };

        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            // Observe first: an unobserved exception must never escalate to a
            // process kill because of our diagnostics.
            e.SetObserved();

            if (TryReserveTaskDump())
            {
                Report("task", e.Exception, isTerminating: false);
            }
            else
            {
                // A storm is itself forensic evidence: count it instead of
                // writing one dump per faulted task.
                var suppressed = Interlocked.Increment(ref _suppressedTaskDumps);
                DebugLog.Emit(DiagnosticLevel.Basic,
                    $"crash: unobserved task dump suppressed (count={suppressed}, min interval {TaskDumpIntervalMs} ms)");
            }
        };

        Dispatcher.UIThread.UnhandledException += (_, e) =>
        {
            // Handled=true keeps the session alive after a UI-callback failure;
            // one file per occurrence (no debounce) so repeats stay visible.
            Report("ui", e.Exception, isTerminating: false);
            e.Handled = true;
        };

        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            try
            {
                DebugLog.Emit(DiagnosticLevel.Basic,
                    $"exit pid={Environment.ProcessId} stage={RuntimeStage.Current}");
                Trace.Flush();
            }
            catch (Exception ex)
            {
                // Process teardown must not throw; the exit marker is best-effort.
                DebugLog.Emit(DiagnosticLevel.Basic, $"exit marker failed ({ex.GetType().Name})");
            }
        };

        DebugLog.Emit(DiagnosticLevel.Basic,
            $"crash handlers installed (dump={options.EffectiveCrashDump} log={options.EffectiveLogFile} verbosity={options.EffectiveVerbosity})");
        return true;
    }

    /// <summary>
    /// Writes one crash dump for <paramref name="exception"/> and returns its
    /// path. Public so tests can exercise the whole path without killing the
    /// process; every installed handler funnels through it.
    /// </summary>
    /// <param name="reason">Cause label: ui | task | crash | bg.</param>
    /// <param name="exception">The exception being reported.</param>
    /// <param name="isTerminating">True when the runtime will terminate.</param>
    /// <param name="directory">Dump directory; null = default location (tests pass temp).</param>
    /// <returns>Written dump path, or null when the write failed.</returns>
    public static string? Report(string reason, Exception exception, bool isTerminating, string? directory = null)
    {
        try
        {
            // The stage records the trigger as the last known action.
            RuntimeStage.Set($"dump.trigger:{reason}");
            var stage = RuntimeStage.Current;
            var report = CrashReport.Capture(exception, isTerminating);
            DebugLog.Emit(DiagnosticLevel.Basic,
                $"crash: reason={reason} type={report.ExceptionType} stage={stage}");

            var path = DumpAndExitService.TriggerAndWriteNow(reason, stage, report, directory);
            return string.IsNullOrEmpty(path) ? null : path;
        }
        catch (Exception ex)
        {
            // Never let reporting throw: one log line is the only safe fallback.
            DebugLog.Emit(DiagnosticLevel.Basic, $"crash: report failed ({ex.GetType().Name})");
            return null;
        }
    }

    /// <summary>
    /// Reserves the unobserved-task dump slot. Returns false when the previous
    /// task dump is younger than <see cref="TaskDumpIntervalMs"/>.
    /// </summary>
    private static bool TryReserveTaskDump()
    {
        var now = Environment.TickCount64;
        var last = Interlocked.Read(ref _lastTaskDumpTicks);
        if (last != 0 && now - last < TaskDumpIntervalMs) return false;
        return Interlocked.CompareExchange(ref _lastTaskDumpTicks, now, last) == last;
    }
}
