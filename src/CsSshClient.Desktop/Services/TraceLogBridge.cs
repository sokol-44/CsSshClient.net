using System.Diagnostics;

namespace CsSshClient.Desktop.Services;

/// <summary>
/// 0.1.40 T5 / 0.2.6: bridges <see cref="Trace"/> (Avalonia's <c>LogToTrace()</c>
/// output, including swallowed "Exception when rendering" lines) into the
/// session log file and DebugLog ring. Bounded/sanitized best-effort.
/// </summary>
public sealed class TraceLogBridge : IDisposable
{
    private readonly TraceListener _listener;
    private bool _disposed;

    /// <summary>Adds a trace listener that appends to <paramref name="writer"/> and DebugLog ring.</summary>
    /// <param name="writer">Shared log writer (must not be disposed before this bridge).</param>
    public TraceLogBridge(TextWriter? writer = null)
    {
        _listener = new BridgingTraceListener(writer);
        Trace.Listeners.Add(_listener);
        // AutoFlush: a crash must not lose the last trace lines to buffering.
        Trace.AutoFlush = true;
    }

    /// <summary>Number of listeners currently attached to <see cref="Trace"/> (test seam).</summary>
    public static int ListenerCount => Trace.Listeners.Count;

    /// <summary>Flushes, detaches and disposes the listener.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try
        {
            Trace.Flush();
        }
        catch (IOException)
        {
            // Best effort: trace output is diagnostics, never a hard dependency.
        }
        Trace.Listeners.Remove(_listener);
        _listener.Dispose();
    }

    /// <summary>Represents bridging trace listener.</summary>
    private sealed class BridgingTraceListener : TraceListener
    {
        private readonly TextWriter? _writer;
        /// <summary>Initializes a new instance of the <see cref="BridgingTraceListener"/> class.</summary>
        /// <param name="writer">The writer.</param>
        public BridgingTraceListener(TextWriter? writer)
        {
            _writer = writer is null ? null : TextWriter.Synchronized(writer);
        }
        /// <summary>Write.</summary>
        /// <param name="message">The message.</param>
        public override void Write(string? message) => WriteLine(message);
        /// <summary>Write Line.</summary>
        /// <param name="message">The message.</param>
        public override void WriteLine(string? message)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            CsSshClient.Core.Services.DebugLog.RecordExternal("trace", message);
            if (_writer is null) return;
            try { _writer.WriteLine(message); _writer.Flush(); } catch { /* diagnostics best effort */ }
        }
    }
}
