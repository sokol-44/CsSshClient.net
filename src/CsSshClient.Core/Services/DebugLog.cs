namespace CsSshClient.Core.Services;

/// <summary>
/// Process-wide debug/verbose logging hub (docs/project-prompts/0.1.2-debug.md §3).
/// BCL-only by architecture rule (Core has zero NuGet dependencies), so this
/// is a hand-rolled multicast sink hub rather than Microsoft.Extensions.Logging.
/// Two emission paths share it: our session/TOFU code calls <see cref="Emit"/>
/// directly; SSH.NET internal ILogger logs are bridged by
/// <c>CsSshClient.Ssh.SshDiagnostics</c>.
/// Security invariant: callers pass only non-secret context (host:port,
/// algorithm names, fingerprints, prompt text, counts) — never passwords,
/// passphrases, key material, or keyboard-interactive responses.
/// </summary>
public static class DebugLog
{
    private static readonly Lock SinkLock = new();
    private static Action<int, string> _sinks = DefaultStderrSink;
    // 0.1.40 T5: forensic sinks (the session log file) must see every line even
    // when diagnostics are Off, so they live in a separate unfiltered list.
    private static Action<int, string> _unfilteredSinks = NoopSink;
    private static volatile int _level; // volatile: read on every Emit from any thread

    // 0.1.38 T4: bounded forensic tail for hang/crash dumps. Unlike sinks it
    // records every emitted line regardless of Level; callers already promise
    // non-secret text (see class contract), so dumps need no extra filtering.
    private const int RingCapacity = 1000;
    private static readonly Queue<string> _ring = new(RingCapacity);
    private static readonly Lock _ringLock = new();

    /// <summary>
    /// Current verbosity threshold; messages below it are dropped.
    /// Default <see cref="DiagnosticLevel.Off"/> (diagnostics are opt-in).
    /// </summary>
    public static DiagnosticLevel Level
    {
        get => (DiagnosticLevel)_level;
        set => _level = (int)value;
    }

    /// <summary>
    /// Emits one diagnostic line when <paramref name="level"/> ≤ <see cref="Level"/>.
    /// Never throws: diagnostics must not break a session, so sink exceptions
    /// are swallowed deliberately (a broken log window cannot kill the transport).
    /// </summary>
    /// <param name="level">Verbosity of this message (1–3).</param>
    /// <param name="message">Pre-formatted, non-secret message text.</param>
    public static void Emit(DiagnosticLevel level, string message)
    {
        // Record before applying the sink threshold: a hung process usually
        // has diagnostics OFF, and its last lines are the most useful evidence.
        lock (_ringLock)
        {
            if (_ring.Count == RingCapacity) _ring.Dequeue();
            _ring.Enqueue($"{DateTimeOffset.UtcNow:HH:mm:ss.fff} debug{(int)level}: {message}");
        }

        var threshold = _level;
        var n = (int)level;

        // Unfiltered (forensic) sinks run before the level gate: a crash dump
        // must be able to show the last actions even with diagnostics off.
        InvokeSinks(Volatile.Read(ref _unfilteredSinks), n, message);

        // Off disables everything; otherwise the message must be at or below the threshold.
        if (threshold == 0 || n == 0 || n > threshold)
        {
            return;
        }

        Action<int, string> sinks;
        lock (SinkLock)
        {
            sinks = _sinks;
        }

        InvokeSinks(sinks, n, message);
    }

    /// <summary>
    /// Invokes each handler independently: a throwing sink (closed window,
    /// broken file) must neither propagate into SSH/terminal code paths nor
    /// starve the remaining sinks in the multicast list.
    /// </summary>
    private static void InvokeSinks(Action<int, string> sinks, int level, string message)
    {
        foreach (var handler in sinks.GetInvocationList())
        {
            try
            {
                ((Action<int, string>)handler)(level, message);
            }
            catch
            {
                // Intentionally swallowed: diagnostics are best-effort by contract.
            }
        }
    }

    /// <summary>
    /// Adds a sink receiving (level, message) pairs for every emitted line
    /// (observer pattern; the UI diagnostics window subscribes here).
    /// The default stderr sink stays registered.
    /// </summary>
    /// <param name="sink">Callback invoked synchronously on the emitting thread.</param>
    public static void AddSink(Action<int, string> sink)
    {
        ArgumentNullException.ThrowIfNull(sink);
        lock (SinkLock)
        {
            _sinks += sink;
        }
    }

    /// <summary>Removes a previously added sink (no-op when absent).</summary>
    /// <param name="sink">The exact delegate instance passed to <see cref="AddSink"/>.</param>
    public static void RemoveSink(Action<int, string> sink)
    {
        ArgumentNullException.ThrowIfNull(sink);
        lock (SinkLock)
        {
            // Removing the last delegate yields null; keep the hub usable.
            _sinks = (_sinks - sink) ?? DefaultStderrSink;
        }
    }

    /// <summary>
    /// 0.1.40 T5: adds a sink that receives EVERY emitted line regardless of
    /// <see cref="Level"/> (the session log file). Unlike <see cref="AddSink"/>,
    /// these run before the verbosity gate so a crash dump/log taken with
    /// diagnostics off still contains the last actions.
    /// </summary>
    /// <param name="sink">Callback invoked synchronously on the emitting thread.</param>
    public static void AddUnfilteredSink(Action<int, string> sink)
    {
        ArgumentNullException.ThrowIfNull(sink);
        lock (SinkLock)
        {
            _unfilteredSinks += sink;
        }
    }

    /// <summary>Removes a previously added unfiltered sink (no-op when absent).</summary>
    /// <param name="sink">The exact delegate instance passed to <see cref="AddUnfilteredSink"/>.</param>
    public static void RemoveUnfilteredSink(Action<int, string> sink)
    {
        ArgumentNullException.ThrowIfNull(sink);
        lock (SinkLock)
        {
            _unfilteredSinks = (_unfilteredSinks - sink) ?? NoopSink;
        }
    }

    /// <summary>
    /// Restores the hub to defaults (Off, stderr-only). Test/DI helper;
    /// production code uses <c>SshDiagnostics.Enable/Disable</c>.
    /// </summary>
    public static void Reset()
    {
        lock (SinkLock)
        {
            _sinks = DefaultStderrSink;
            _unfilteredSinks = NoopSink;
        }
        lock (_ringLock)
        {
            _ring.Clear();
        }
        _level = 0;
    }

    /// <summary>
    /// 0.1.38 T4: returns the last <paramref name="count"/> emitted lines for
    /// a state dump, oldest first. Independent of <see cref="Level"/> so a
    /// dump taken with diagnostics off still has forensic context.
    /// </summary>
    /// <param name="count">Maximum number of lines to return; non-positive = empty.</param>
    public static IReadOnlyList<string> Tail(int count = 100)
    {
        if (count <= 0) return [];
        lock (_ringLock)
        {
            return _ring.TakeLast(Math.Min(count, _ring.Count)).ToArray();
        }
    }

    /// <summary>
    /// 0.2.6: records an external diagnostic line (e.g. Avalonia/Trace) into the ring only.
    /// Does not invoke sinks to avoid feedback loops with trace/file listeners.
    /// </summary>
    public static void RecordExternal(string source, string message)
    {
        if (string.IsNullOrWhiteSpace(message)) return;
        var sanitized = message.Replace('\r', ' ').Replace('\n', ' ').Trim();
        if (sanitized.Length > 1024) sanitized = sanitized[..1024] + "...";
        lock (_ringLock)
        {
            if (_ring.Count == RingCapacity) _ring.Dequeue();
            _ring.Enqueue($"{DateTimeOffset.UtcNow:HH:mm:ss.fff} {source}: {sanitized}");
        }
    }

    /// <summary>
    /// Default sink: stderr with the OpenSSH-style <c>debugN: </c> prefix
    /// (spec §3 — never stdout, so piped data streams stay clean).
    /// </summary>
    private static void DefaultStderrSink(int level, string message)
        => Console.Error.WriteLine($"debug{level}: {message}");

    /// <summary>Empty unfiltered-sink placeholder so the delegate list is never null.</summary>
    private static void NoopSink(int level, string message)
    {
        // No sink registered.
    }
}