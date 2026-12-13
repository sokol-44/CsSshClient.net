using CsSshClient.Core.Services;

namespace CsSshClient.Core.Tests;

/// <summary>
/// 0.1.2 T1: <see cref="DebugLog"/> hub contract — level filtering, stderr
/// default sink with debugN prefix, multicast add/remove, never-throwing
/// dispatch, thread safety. Governing spec: docs/project-prompts/0.1.2-debug.md §1/§3.
/// Serialized: the hub is process-wide static state.
/// </summary>
[Collection("DebugLog")]
public sealed class DebugLogTests : IDisposable
{
    /// <summary>Restores hub defaults after each test so suites stay isolated.</summary>
    public void Dispose() => DebugLog.Reset();

    /// <summary>Captures (level, message) pairs into a list sink.</summary>
    private static List<(int Level, string Message)> Capture(out Action<int, string> sink)
    {
        var lines = new List<(int, string)>();
        sink = (n, m) => { lock (lines) lines.Add((n, m)); };
        DebugLog.AddSink(sink);
        return lines;
    }

    /// <summary>Off (default) drops everything, even level-1 messages.</summary>
    [Fact]
    public void Off_DropsAllMessages()
    {
        var lines = Capture(out var sink);
        DebugLog.Level = DiagnosticLevel.Off;
        DebugLog.Emit(DiagnosticLevel.Basic, "x");
        DebugLog.Emit(DiagnosticLevel.Trace, "y");
        Assert.Empty(lines);
        DebugLog.RemoveSink(sink);
    }

    /// <summary>Messages above the threshold are dropped; at/below pass with their own level number.</summary>
    [Fact]
    public void LevelFilter_KeepsAtOrBelowThreshold()
    {
        var lines = Capture(out var sink);
        DebugLog.Level = DiagnosticLevel.Detailed; // 2
        DebugLog.Emit(DiagnosticLevel.Basic, "one");
        DebugLog.Emit(DiagnosticLevel.Detailed, "two");
        DebugLog.Emit(DiagnosticLevel.Trace, "three");
        Assert.Equal(new[] { (1, "one"), (2, "two") }, lines);
        DebugLog.RemoveSink(sink);
    }

    /// <summary>Default sink writes debugN-prefixed lines to stderr, never stdout (spec §3).</summary>
    [Fact]
    public void DefaultSink_Stderr_DebugPrefix()
    {
        var err = new StringWriter();
        var stdout = new StringWriter();
        var originalErr = Console.Error;
        var originalOut = Console.Out;
        Console.SetError(err);
        Console.SetOut(stdout);
        try
        {
            DebugLog.Level = DiagnosticLevel.Trace;
            DebugLog.Emit(DiagnosticLevel.Basic, "connect host:22");
            DebugLog.Emit(DiagnosticLevel.Trace, "packet detail");
        }
        finally
        {
            // Restore the runner's streams even if an assertion throws.
            Console.SetError(originalErr);
            Console.SetOut(originalOut);
        }
        Assert.Contains("debug1: connect host:22", err.ToString());
        Assert.Contains("debug3: packet detail", err.ToString());
        Assert.Equal(string.Empty, stdout.ToString());
    }

    /// <summary>Added sinks receive alongside the default; removal detaches exactly that sink.</summary>
    [Fact]
    public void AddRemoveSink_MulticastAndDetach()
    {
        var a = Capture(out var sinkA);
        var b = Capture(out var sinkB);
        DebugLog.Level = DiagnosticLevel.Basic;
        DebugLog.Emit(DiagnosticLevel.Basic, "both");
        DebugLog.RemoveSink(sinkA);
        DebugLog.Emit(DiagnosticLevel.Basic, "only-b");
        Assert.Single(a);
        Assert.Equal(2, b.Count);
        DebugLog.RemoveSink(sinkB);
    }

    /// <summary>A throwing sink must not propagate — diagnostics never break sessions.</summary>
    [Fact]
    public void ThrowingSink_Swallowed_OtherSinksStillReceive()
    {
        Action<int, string> bad = (_, _) => throw new InvalidOperationException("sink broke");
        DebugLog.AddSink(bad);
        var lines = Capture(out var good);
        DebugLog.Level = DiagnosticLevel.Basic;
        // Per-sink isolation: the good sink still receives despite the bad one.
        DebugLog.Emit(DiagnosticLevel.Basic, "survives");
        Assert.Single(lines);
        DebugLog.RemoveSink(bad);
        DebugLog.RemoveSink(good);
    }

    /// <summary>Reset restores Off + stderr-only (added sinks gone).</summary>
    [Fact]
    public void Reset_ClearsLevelAndSinks()
    {
        var lines = Capture(out var sink);
        DebugLog.Level = DiagnosticLevel.Trace;
        DebugLog.Reset();
        Assert.Equal(DiagnosticLevel.Off, DebugLog.Level);
        DebugLog.Level = DiagnosticLevel.Trace;
        DebugLog.Emit(DiagnosticLevel.Basic, "after-reset");
        Assert.Empty(lines); // sink removed by Reset
        _ = sink;
    }

    /// <summary>Concurrent emit/add/remove must not throw or corrupt the sink list.</summary>
    [Fact]
    public async Task ConcurrentEmitAddRemove_ThreadSafe()
    {
        DebugLog.Level = DiagnosticLevel.Trace;
        var count = 0;
        Action<int, string> sink = (_, _) => Interlocked.Increment(ref count);
        var tasks = Enumerable.Range(0, 8).Select(i => Task.Run(() =>
        {
            for (var j = 0; j < 500; j++)
            {
                // Churn sinks while emitting: exercises the lock-protected swap.
                DebugLog.AddSink(sink);
                DebugLog.Emit(DiagnosticLevel.Basic, $"t{i}-{j}");
                DebugLog.RemoveSink(sink);
            }
        })).ToArray();
        await Task.WhenAll(tasks).WaitAsync(TestContext.Current.CancellationToken);
        Assert.True(count > 0);
    }

    /// <summary>The 0.1.38 dump tail records lines even when sinks are filtered off.</summary>
    [Fact]
    public void Tail_RecordsLinesRegardlessOfLevel()
    {
        DebugLog.Level = DiagnosticLevel.Off;
        DebugLog.Emit(DiagnosticLevel.Basic, "forensic-one");
        DebugLog.Emit(DiagnosticLevel.Trace, "forensic-two");
        var tail = DebugLog.Tail(10);
        Assert.Contains(tail, l => l.EndsWith("debug1: forensic-one", StringComparison.Ordinal));
        Assert.Contains(tail, l => l.EndsWith("debug3: forensic-two", StringComparison.Ordinal));
    }

    /// <summary>The ring is bounded and returns the newest lines first-to-last.</summary>
    [Fact]
    public void Tail_BoundedToNewestEntries()
    {
        for (var i = 0; i < 1200; i++) DebugLog.Emit(DiagnosticLevel.Basic, $"line-{i}");
        var tail = DebugLog.Tail(3);
        Assert.Equal(3, tail.Count);
        Assert.EndsWith("debug1: line-1197", tail[0], StringComparison.Ordinal);
        Assert.EndsWith("debug1: line-1198", tail[1], StringComparison.Ordinal);
        Assert.EndsWith("debug1: line-1199", tail[2], StringComparison.Ordinal);
        Assert.Equal(1000, DebugLog.Tail(2000).Count);
        Assert.Empty(DebugLog.Tail(0));
    }

    /// <summary>Null sink arguments are rejected (argument validation).</summary>
    [Fact]
    public void NullSink_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => DebugLog.AddSink(null!));
        Assert.Throws<ArgumentNullException>(() => DebugLog.RemoveSink(null!));
    }
}

/// <summary>Serializes tests that mutate the process-wide DebugLog hub.</summary>
[CollectionDefinition("DebugLog", DisableParallelization = true)]
public sealed class DebugLogCollection;