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
/// idempotent so repeated <see cref="Install(CommandLineOptions)"/> calls cannot double-report.
/// </summary>
public static class CrashDiagnostics
{
    /// <summary>Minimum spacing between unobserved-task dumps (storm guard).</summary>
    private const long TaskDumpIntervalMs = 10_000;

    private static readonly Lock Gate = new();
    private static bool _installed;
    private static long _lastTaskDumpTicks;
    private static int _suppressedTaskDumps;
    private static int _observedTaskCrashes;

    private static string? _dumpDirectory;
    private static string _crashDumpMode = "off";

    /// <summary>
    /// Registers crash diagnostics handlers using command-line options only.
    /// </summary>
    /// <param name="options">Command-line options.</param>
    /// <returns><c>true</c> when this call installed the handlers; otherwise <c>false</c>.</returns>
    public static bool Install(CommandLineOptions options) => Install(options, null);

    /// <summary>
    /// Registers AppDomain, unobserved-task, Avalonia-dispatcher and process-exit
    /// handlers once.
    /// </summary>
    /// <param name="options">Command-line options.</param>
    /// <param name="diag">Resolved diagnostics configuration, if available.</param>
    /// <returns><c>true</c> when this call installed the handlers; otherwise <c>false</c>.</returns>
    public static bool Install(CommandLineOptions options, DiagnosticsResolvedConfig? diag)
    {
        lock (Gate)
        {
            if (_installed) return false;
            _installed = true;
            _dumpDirectory = diag?.DumpDirectory;
            _crashDumpMode = diag?.Config.CrashDumpMode ?? (options.EffectiveCrashDump ? "managed" : "off");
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
            Interlocked.Increment(ref _observedTaskCrashes);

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

            if (isTerminating) DumpAndExitService.LastExitCode = DumpAndExitService.CrashDumpExitCode;
            var path = DumpAndExitService.TriggerAndWriteNow(reason, stage, report, directory ?? _dumpDirectory);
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
    /// 0.1.40 T6: schedules a synthetic crash of the requested kind so an
    /// operator can verify that every hook really writes a dump. Dev/diagnostic
    /// only (<c>--test-crash</c>); never called by normal startup.
    /// </summary>
    /// <param name="kind">Which hook to exercise: UI thread, plain background thread or unobserved task.</param>
    /// <param name="delay">Delay before the fault, so the window exists and the log is open.</param>
    public static void ScheduleTestCrash(TestCrashKind kind, TimeSpan delay = default)
    {
        if (delay <= TimeSpan.Zero) delay = TimeSpan.FromMilliseconds(250);
        // Stage first: the dump's stage= must name the source even for the
        // terminate-on-unhandled path, where nothing else runs afterwards.
        RuntimeStage.Set($"test-crash.{kind.ToString().ToLowerInvariant()}");
        DebugLog.Emit(DiagnosticLevel.Basic, $"test-crash scheduled kind={kind} delay={delay.TotalMilliseconds} ms");

        _ = Task.Run(async () =>
        {
            await Task.Delay(delay);
            switch (kind)
            {
                case TestCrashKind.Ui:
                    // Posted to the dispatcher: the hook marks it handled, so the
                    // app keeps running and the operator closes it manually.
                    Dispatcher.UIThread.Post(
                        () => throw new InvalidOperationException("--test-crash=ui"));
                    break;

                case TestCrashKind.Background:
                    // Non-background so the process cannot exit before the
                    // AppDomain hook has written its dump.
                    new Thread(() => throw new InvalidOperationException("--test-crash=bg"))
                    {
                        IsBackground = false,
                        Name = "test-crash-bg",
                    }.Start();
                    break;

                case TestCrashKind.Task:
                    // Fault and drop the task, then collect from a separate
                    // thread: the creating frame must be gone before the task
                    // becomes unreachable, otherwise the holder is never
                    // finalized and the unobserved hook never fires.
                    FaultAndDropTask();
                    break;
            }
        });
    }

    /// <summary>
    /// 0.1.40 T6: faults a task, drops every reference to it, then collects from
    /// a dedicated thread so the exception holder's finalizer can run and raise
    /// <see cref="TaskScheduler.UnobservedTaskException"/>. The loop is bounded;
    /// an unobserved dump that never fires is logged as an explicit failure.
    /// </summary>
    private static void FaultAndDropTask()
    {
        _ = Task.Run(() => throw new InvalidOperationException("--test-crash=task"));
        new Thread(() =>
        {
            // Let the faulted task complete and its frame die before collecting.
            Thread.Sleep(200);
            var passes = ForceTaskFinalizers(10);
            DebugLog.Emit(DiagnosticLevel.Basic,
                $"test-crash=task finalizer passes={passes} observed={Volatile.Read(ref _observedTaskCrashes)}");
            if (Volatile.Read(ref _observedTaskCrashes) == 0)
            {
                // Explicit failure rather than a silent no-op: a task dump that
                // never fires is a real diagnostic gap worth reporting.
                DebugLog.Emit(DiagnosticLevel.Basic, "test-crash=task not observed after finalizer loop");
            }
        })
        {
            IsBackground = true,
            Name = "test-crash-gc",
        }.Start();
    }

    /// <summary>
    /// 0.1.40 T6: bounded <c>GC.Collect</c> +
    /// <c>GC.WaitForPendingFinalizers</c> loop that lets
    /// <see cref="TaskScheduler.UnobservedTaskException"/> fire without hanging.
    /// </summary>
    /// <param name="maxPasses">Upper bound on collection passes (must be positive).</param>
    /// <returns>Number of passes actually used (0 when nothing was pending).</returns>
    public static int ForceTaskFinalizers(int maxPasses)
    {
        if (maxPasses <= 0) return 0;
        var passes = 0;
        for (var i = 0; i < maxPasses; i++)
        {
            passes++;
            GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);
            GC.WaitForPendingFinalizers();
            if (Volatile.Read(ref _observedTaskCrashes) > 0) break;
            // Give the finalizer queue a chance to run the task holder's
            // finalizer before the next pass (bounded: no unbounded sleep).
            Thread.Sleep(100);
        }
        return passes;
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
