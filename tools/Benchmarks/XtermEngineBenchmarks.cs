using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Jobs;
using XtermSharp;
// Disambiguate from the LightSshClient.Terminal namespace imported by sibling files.
using XtermTerminal = XtermSharp.Terminal;

namespace LightSshClient.Benchmarks;

/// <summary>
/// Direct XtermSharp parse cost without the bridge lock/slicing. Covers plain
/// glyph writes, CSI/OSC-heavy input, and the committed fuzz crash reproducers
/// from 0.1.5/0.1.7. Any optimization hinted at here must go through the
/// vendor-edit convention with a regression test — parser semantics stay fixed.
/// </summary>
[MemoryDiagnoser]
[SimpleJob(RuntimeMoniker.Net10_0, launchCount: 1, warmupCount: 3, iterationCount: 10)]
public sealed class XtermEngineBenchmarks
{
    private XtermTerminal _terminal = null!;

    /// <summary>Creates the same 80x24 engine shape the production bridge uses.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _terminal = new XtermTerminal(new SimpleTerminalDelegate(), new TerminalOptions
        {
            Cols = 80,
            Rows = 24,
            Scrollback = 1000,
            ConvertEol = false,
            TermName = "xterm-256color"
        });
    }

    /// <summary>8 KiB of plain text (baseline parse cost).</summary>
    [Benchmark(Baseline = true)]
    public void ParsePlain8K() => _terminal.Feed(BenchmarkPayloads.Plain8K, BenchmarkPayloads.Plain8K.Length);

    /// <summary>8 KiB of SGR/cursor/OSC color sequences.</summary>
    [Benchmark]
    public void ParseEscapeHeavy8K()
        => _terminal.Feed(BenchmarkPayloads.EscapeHeavy8K, BenchmarkPayloads.EscapeHeavy8K.Length);

    /// <summary>Replays every committed crash artifact through the parser in one operation.</summary>
    [Benchmark]
    public void ParseCrashReplays()
    {
        foreach (var payload in BenchmarkPayloads.CrashReplays)
        {
            _terminal.Feed(payload, payload.Length);
        }
    }
}
