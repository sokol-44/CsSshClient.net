using System.Diagnostics;

namespace CsSshClient.Desktop.Services;

/// <summary>
/// 0.1.40 T5: bridges <see cref="Trace"/> (Avalonia's <c>LogToTrace()</c>
/// output, including swallowed "Exception when rendering" lines) into the
/// session log file. Writes through the <see cref="CsSshClient.Core.Services.LogFileSink"/>
/// writer so both sources share one synchronized handle. BCL-only.
/// </summary>
public sealed class TraceLogBridge : IDisposable
{
    private readonly TextWriterTraceListener _listener;
    private bool _disposed;

    /// <summary>Adds a trace listener that appends to <paramref name="writer"/>.</summary>
    /// <param name="writer">Shared log writer (must not be disposed before this bridge).</param>
    public TraceLogBridge(TextWriter writer)
    {
        ArgumentNullException.ThrowIfNull(writer);
        // The listener disposes the writer it is given; wrap the shared writer so
        // disposal stays with LogFileSink (which owns the handle).
        _listener = new TextWriterTraceListener(new NonClosingTextWriter(TextWriter.Synchronized(writer)));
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

    /// <summary>
    /// Delegating writer whose disposal is a no-op: the underlying session log
    /// writer is owned by <c>LogFileSink</c>, not by the trace listener.
    /// </summary>
    private sealed class NonClosingTextWriter(TextWriter inner) : TextWriter
    {
        /// <inheritdoc />
        public override System.Text.Encoding Encoding => inner.Encoding;

        /// <inheritdoc />
        public override void Write(char value) => inner.Write(value);

        /// <inheritdoc />
        public override void Write(string? value) => inner.Write(value);

        /// <inheritdoc />
        public override void WriteLine(string? value) => inner.WriteLine(value);

        /// <inheritdoc />
        public override void Flush() => inner.Flush();

        /// <summary>Intentionally does not dispose the shared writer.</summary>
        protected override void Dispose(bool disposing)
        {
            // The session log sink owns the underlying handle.
        }
    }
}
