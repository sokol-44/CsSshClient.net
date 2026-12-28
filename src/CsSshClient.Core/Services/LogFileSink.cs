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
    private static LogFileSink? _current;

    private readonly Lock _gate = new();
    private readonly Action<int, string> _sink;
    private bool _disposed;
    private bool _closed;
    private long _linesWritten;
    private long _lastWriteUtcTicks;

    /// <summary>Active session log sink, if any (diagnostics only).</summary>
    public static LogFileSink? Current => Volatile.Read(ref _current);

    /// <summary>Absolute path of the log file this sink writes.</summary>
    public string Path { get; }

    /// <summary>True after Dispose/close path has run.</summary>
    public bool IsClosed { get { lock (_gate) return _closed; } }

    /// <summary>Number of lines written successfully.</summary>
    public long LinesWritten => Interlocked.Read(ref _linesWritten);

    /// <summary>UTC ticks of last successful write, or 0.</summary>
    public long LastWriteUtcTicks => Interlocked.Read(ref _lastWriteUtcTicks);

    private readonly long _maxFileBytes;
    private long _bytesWritten;
    private int _rollIndex;

    /// <summary>
    /// Opens (or appends to) <paramref name="path"/> and registers the sink.
    /// The parent directory is created when missing.
    /// </summary>
    /// <param name="path">Log file path (absolute or CWD-relative).</param>
    public LogFileSink(string path) : this(path, 0) { }

    /// <summary>Log File Sink.</summary>
    /// <param name="path">The path.</param>
    /// <param name="maxFileBytes">The max file bytes.</param>
    public LogFileSink(string path, long maxFileBytes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        Path = System.IO.Path.GetFullPath(path);
        _maxFileBytes = maxFileBytes > 0 ? maxFileBytes : 0;
        var directory = System.IO.Path.GetDirectoryName(Path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
            DiagnosticsFileSecurity.TryRestrictToOwner(directory, isDirectory: true);
        }

        // FileShare.Read lets a tail/editor read the file while the app writes;
        // FileShare.ReadWrite additionally allows the trace bridge writer.
        var stream = new FileStream(Path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
        DiagnosticsFileSecurity.TryRestrictToOwner(Path, isDirectory: false);
        _bytesWritten = stream.Length;
        Writer = TextWriter.Synchronized(new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true });
        _sink = Write;
        DebugLog.AddUnfilteredSink(_sink);
        Volatile.Write(ref _current, this);
    }

    /// <summary>
    /// Shared synchronized writer, used by the desktop trace bridge so both
    /// sources append to the same file without interleaving lines.
    /// </summary>
    public TextWriter Writer { get; private set; }

    /// <summary>Appends one flushed line; never throws into the emitter.</summary>
    private void Write(int level, string message)
    {
        lock (_gate)
        {
            if (_disposed) return;
            try
            {
                var line = $"{DateTimeOffset.UtcNow:O} debug{level}: {message}";
                RotateIfNeeded(line);
                Writer.WriteLine(line);
                _bytesWritten += Encoding.UTF8.GetByteCount(line) + Environment.NewLine.Length;
                Interlocked.Increment(ref _linesWritten);
                Interlocked.Exchange(ref _lastWriteUtcTicks, DateTimeOffset.UtcNow.UtcTicks);
            }
            catch (Exception ex) when (ex is IOException or ObjectDisposedException)
            {
                // Best effort: a broken log file must not break the session.
                _disposed = true;
            }
        }
    }

    /// <summary>Rotate If Needed.</summary>
    /// <param name="nextLine">The next line.</param>
    private void RotateIfNeeded(string nextLine)
    {
        if (_maxFileBytes <= 0) return;
        var nextBytes = Encoding.UTF8.GetByteCount(nextLine) + Environment.NewLine.Length;
        if (_bytesWritten + nextBytes <= _maxFileBytes) return;
        try
        {
            Writer.Flush();
            Writer.Dispose();
        }
        catch { /* best effort */ }

        try
        {
            var dir = System.IO.Path.GetDirectoryName(Path) ?? ".";
            var name = System.IO.Path.GetFileNameWithoutExtension(Path);
            var ext = System.IO.Path.GetExtension(Path);
            var stamp = DateTimeOffset.UtcNow.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
            var rolled = System.IO.Path.Combine(dir, $"{name}-{stamp}-{++_rollIndex}{ext}");
            if (File.Exists(Path))
                File.Move(Path, rolled);
        }
        catch { /* best effort */ }

        var stream = new FileStream(Path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);
        DiagnosticsFileSecurity.TryRestrictToOwner(Path, isDirectory: false);
        _bytesWritten = 0;
        Writer = TextWriter.Synchronized(new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true });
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
        Interlocked.CompareExchange(ref _current, null, this);
    }

    /// <summary>Diagnostic snapshot for crash/hang dumps.</summary>
    public string DescribeState()
    {
        var last = Interlocked.Read(ref _lastWriteUtcTicks);
        var lastText = last > 0 ? new DateTimeOffset(last, TimeSpan.Zero).ToString("O") : "never";
        return $"path={Path} closed={IsClosed} lines={LinesWritten} last_write_utc={lastText}";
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
