namespace CsSshClient.Core.Services;

/// <summary>
/// 0.1.40 T3: immutable snapshot of one managed exception, captured at the
/// point of failure. Crash handlers pass it to
/// <see cref="DumpAndExitService.TriggerAndWriteNow"/> so the dump contains the
/// exception chain and the thread it came from — not just the process state.
/// BCL-only (Core has no NuGet dependencies) and safe to build on any thread.
/// </summary>
/// <param name="ExceptionType">Most specific type name (first inner exception for aggregates).</param>
/// <param name="Message">Exception message; aggregate inner messages joined with <c>; </c>.</param>
/// <param name="FullText"><see cref="Exception.ToString"/> including inner/aggregate chains.</param>
/// <param name="IsTerminating">True when the runtime will terminate the process after the handler.</param>
/// <param name="ThreadId">Managed thread id of the crashing thread.</param>
/// <param name="ThreadName">Name of the crashing thread; empty when unnamed.</param>
/// <param name="Apartment">Thread apartment on Windows; <c>n/a</c> elsewhere.</param>
/// <param name="IsThreadPoolThread">True when the crash came from the thread pool.</param>
/// <param name="CapturedStackTrace">Current stack (may differ from the throw site); null when unavailable.</param>
public sealed record CrashReport(
    string ExceptionType,
    string Message,
    string FullText,
    bool IsTerminating,
    int ThreadId,
    string ThreadName,
    string Apartment,
    bool IsThreadPoolThread,
    string? CapturedStackTrace)
{
    /// <summary>Upper bound for <see cref="CapturedStackTrace"/> so a deep stack cannot bloat the dump.</summary>
    private const int MaxCapturedStackChars = 32 * 1024;

    /// <summary>
    /// Captures <paramref name="exception"/> and the calling thread's context.
    /// Never throws: a crash handler that throws loses its own evidence.
    /// </summary>
    /// <param name="exception">The exception being reported.</param>
    /// <param name="isTerminating">Whether the runtime will terminate the process.</param>
    /// <returns>A populated report.</returns>
    public static CrashReport Capture(Exception exception, bool isTerminating)
    {
        ArgumentNullException.ThrowIfNull(exception);

        var thread = Thread.CurrentThread;
        var (type, message) = Describe(exception);
        return new CrashReport(
            type,
            message,
            exception.ToString(),
            isTerminating,
            Environment.CurrentManagedThreadId,
            thread.Name ?? string.Empty,
            ApartmentOf(thread),
            thread.IsThreadPoolThread,
            CaptureStack());
    }

    /// <summary>
    /// Resolves the type/message to surface. An <see cref="AggregateException"/>
    /// is reported by its first inner exception (the actionable one), while all
    /// inner messages are kept so no failure is hidden.
    /// </summary>
    private static (string Type, string Message) Describe(Exception exception)
    {
        if (exception is AggregateException { InnerExceptions.Count: > 0 } aggregate)
        {
            var first = aggregate.InnerExceptions[0];
            var type = first.GetType().FullName ?? first.GetType().Name;
            var message = string.Join("; ", aggregate.InnerExceptions.Select(inner => inner.Message));
            return (type, message);
        }

        return (exception.GetType().FullName ?? exception.GetType().Name, exception.Message);
    }

    /// <summary>
    /// Reads the thread apartment. <see cref="Thread.GetApartmentState"/> is
    /// Windows-only and throws <see cref="PlatformNotSupportedException"/> on
    /// Unix, so the platform is checked first and the call is guarded anyway.
    /// </summary>
    private static string ApartmentOf(Thread thread)
    {
        if (!OperatingSystem.IsWindows()) return "n/a";
        try
        {
            return thread.GetApartmentState().ToString();
        }
        catch (PlatformNotSupportedException)
        {
            // Defensive: a trimmed runtime may not expose apartment state.
            return "n/a";
        }
    }

    /// <summary>
    /// Current stack text, capped. Used to show where the handler ran; the
    /// exception's own <c>ToString()</c> keeps the original throw site.
    /// </summary>
    private static string? CaptureStack()
    {
        try
        {
            var stack = Environment.StackTrace;
            return stack.Length <= MaxCapturedStackChars
                ? stack
                : stack[..MaxCapturedStackChars] + Environment.NewLine + "... stack truncated ...";
        }
        catch (Exception)
        {
            // Stack capture can fail under a broken runtime state; the dump is
            // still useful without it.
            return null;
        }
    }
}
