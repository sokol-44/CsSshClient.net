using System.Text;

namespace CsSshClient.Core.Services;

/// <summary>
/// 0.1.40 T5: append-only session log sink. Writes one line per diagnostic
/// event (<c>&lt;utc:O&gt; debug&lt;level&gt;: &lt;message&gt;</c>) and is
/// registered as an UNFILTERED sink on <see cref="DebugLog"/>: the log must
/// contain the last actions even when diagnostics are Off, because that is
/// exactly the state in which a crash usually happens. Thread-safe (SSH,
/// terminal and UI threads emit concurrently). BCL-only.
/// </summary>
public sealed class LogFileSink : IDisposable
{
    private readonly Lock _gate = new();
    private readonly Action<int, string> _sink;
    private bool _disposed;
    private bool _closed;

    /// <summary>Absolute path of the log file this sink writes.</summary>
    public string Path { get; }

    /// <summary>
    /// Opens (or appends to) <paramref name="path"/> and registers the sink.
    /// The parent directory is created when missing.
    /// </summary>
    /// <param name="path">Log file path (absolute or CWD-relative).</param>
    public LogFileSink(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        Path = System.IO.Path.GetFullPath(path);
        var directory = System.IO.Path.GetDirectoryName(Path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        // FileShare.Read lets a tail/editor read the file while the app writes;
        // FileShare.ReadWrite additionally allows the trace bridge writer.
        var stream = new FileStream(Path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
        Writer = TextWriter.Synchronized(new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true });
        _sink = Write;
        DebugLog.AddUnfilteredSink(_sink);
    }

    /// <summary>
    /// Shared synchronized writer, used by the desktop trace bridge so both
    /// sources append to the same file without interleaving lines.
    /// </summary>
    public TextWriter Writer { get; }

    /// <summary>Appends one flushed line; never throws into the emitter.</summary>
    private void Write(int level, string message)
    {
        lock (_gate)
        {
            if (_disposed) return;
            try
            {
                Writer.WriteLine($"{DateTimeOffset.UtcNow:O} debug{level}: {message}");
            }
            catch (Exception ex) when (ex is IOException or ObjectDisposedException)
            {
                // Best effort: a broken log file must not break the session.
                _disposed = true;
            }
        }
    }

    /// <summary>Unregisters the sink, flushes and closes the file.</summary>
    public void Dispose()
    {
        DebugLog.RemoveUnfilteredSink(_sink);
        lock (_gate)
        {
            _disposed = true;
            if (_closed) return;
            _closed = true;
            TryClose();
        }
    }

    /// <summary>Flush + dispose; IO errors on teardown are swallowed.</summary>
    private void TryClose()
    {
        try
        {
            Writer.Flush();
            Writer.Dispose();
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException)
        {
            // Best effort: the file is already unusable at this point.
        }
    }
}
