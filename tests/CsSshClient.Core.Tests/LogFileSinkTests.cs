using CsSshClient.Core.Services;

namespace CsSshClient.Core.Tests;

/// <summary>
/// 0.1.40 T5: the session log must record every emitted line even with
/// diagnostics Off (that is the usual crash state), stay line-atomic under
/// concurrent writers, append across restarts, and survive disposal.
/// </summary>
[Collection("DebugLog")]
public sealed class LogFileSinkTests : IDisposable
{
    /// <summary>Restores the process-wide DebugLog hub after each test.</summary>
    public void Dispose() => DebugLog.Reset();

    /// <summary>Level Off still writes to the file (unfiltered forensic sink).</summary>
    [Fact]
    public void WritesWhileLevelOff()
    {
        var path = NewLogPath();
        try
        {
            using var sink = new LogFileSink(path);
            DebugLog.Level = DiagnosticLevel.Off;
            DebugLog.Emit(DiagnosticLevel.Basic, "marker-off-1234");

            var text = ReadLog(path);
            Assert.Contains("debug1: marker-off-1234", text);
            Assert.Contains("T", text); // ISO-8601 timestamp prefix
        }
        finally
        {
            Cleanup(path);
        }
    }

    /// <summary>Lines stay time-ordered and flushed before Dispose.</summary>
    [Fact]
    public void LinesAreOrderedAndFlushed()
    {
        var path = NewLogPath();
        try
        {
            using var sink = new LogFileSink(path);
            DebugLog.Emit(DiagnosticLevel.Basic, "first-40a1");
            DebugLog.Emit(DiagnosticLevel.Detailed, "second-40a1");

            var text = ReadLog(path);
            Assert.True(text.IndexOf("first-40a1", StringComparison.Ordinal)
                < text.IndexOf("second-40a1", StringComparison.Ordinal));
        }
        finally
        {
            Cleanup(path);
        }
    }

    /// <summary>Concurrent emitters produce whole lines, never interleaved fragments.</summary>
    [Fact]
    public void ConcurrentWritesStayWhole()
    {
        var path = NewLogPath();
        try
        {
            using var sink = new LogFileSink(path);
            Parallel.For(0, 2, worker =>
            {
                for (var i = 0; i < 50; i++)
                {
                    DebugLog.Emit(DiagnosticLevel.Basic, $"concurrent-{worker}-{i}");
                }
            });

            var lines = ReadLogLines(path);
            var matches = lines.Where(line => line.Contains("concurrent-", StringComparison.Ordinal)).ToArray();
            Assert.Equal(100, matches.Length);
            Assert.All(matches, line => Assert.Single(line.Split("concurrent-", StringSplitOptions.None).Skip(1)));
        }
        finally
        {
            Cleanup(path);
        }
    }

    /// <summary>Dispose closes the handle; later emits neither throw nor append.</summary>
    [Fact]
    public void DisposeClosesSink()
    {
        var path = NewLogPath();
        try
        {
            var sink = new LogFileSink(path);
            DebugLog.Emit(DiagnosticLevel.Basic, "before-dispose-40a1");
            sink.Dispose();

            DebugLog.Emit(DiagnosticLevel.Basic, "after-dispose-40a1");

            var text = ReadLog(path);
            Assert.Contains("before-dispose-40a1", text);
            Assert.DoesNotContain("after-dispose-40a1", text);
        }
        finally
        {
            Cleanup(path);
        }
    }

    /// <summary>A second sink appends to the same file instead of truncating it.</summary>
    [Fact]
    public void SecondSinkAppends()
    {
        var path = NewLogPath();
        try
        {
            using (var first = new LogFileSink(path))
            {
                DebugLog.Emit(DiagnosticLevel.Basic, "run-one-40a1");
            }
            using (var second = new LogFileSink(path))
            {
                DebugLog.Emit(DiagnosticLevel.Basic, "run-two-40a1");
            }

            var text = ReadLog(path);
            Assert.Contains("run-one-40a1", text);
            Assert.Contains("run-two-40a1", text);
        }
        finally
        {
            Cleanup(path);
        }
    }

    /// <summary>Reads a log while the sink keeps its write handle open.</summary>
    private static string ReadLog(string path)
    {
        // FileShare.ReadWrite is required to coexist with the writer's handle.
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>Line view of <see cref="ReadLog"/>.</summary>
    private static string[] ReadLogLines(string path)
        => ReadLog(path).Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Unique temp log path.</summary>
    private static string NewLogPath()
        => Path.Combine(Path.GetTempPath(), "lsc-log-test-" + Guid.NewGuid().ToString("N"), "session.log");

    /// <summary>Best-effort temp cleanup.</summary>
    private static void Cleanup(string path)
    {
        try
        {
            var directory = Path.GetDirectoryName(path);
            if (directory is not null) Directory.Delete(directory, recursive: true);
        }
        catch (IOException)
        {
            // Best-effort temp cleanup.
        }
    }
}
