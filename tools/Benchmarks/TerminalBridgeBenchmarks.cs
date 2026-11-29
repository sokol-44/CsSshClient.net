using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Jobs;
using LightSshClient.Terminal.Bridge;

namespace LightSshClient.Benchmarks;

/// <summary>
/// Production inbound path: <see cref="TerminalBridge"/> receives ISshSession
/// DataReceived, copies to an ArrayPool rental, feeds 512 B slices under the
/// terminal lock, then flips the dirty flag. Measures slice-count and
/// escape-density effects plus the flag overhead (ties to 0.1.13 allocation
/// targets; no code changes are made from these numbers).
/// </summary>
[MemoryDiagnoser]
[SimpleJob(RuntimeMoniker.Net10_0, launchCount: 1, warmupCount: 3, iterationCount: 10)]
public sealed class TerminalBridgeBenchmarks
{
    private FakeSshSession _session = null!;
    private TerminalBridge _bridge = null!;

    /// <summary>Attaches a fake session once; terminal state accumulates across iterations like a live tab.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _session = new FakeSshSession();
        _bridge = new TerminalBridge();
        _bridge.Attach(_session);
    }

    /// <summary>One 512 B packet — a single locked feed slice per operation.</summary>
    [Benchmark(Baseline = true)]
    public void Feed512BytePacket() => _session.Emit(BenchmarkPayloads.Plain512);

    /// <summary>8 KiB packet — 16 locked feed slices with a 4 ms yield budget.</summary>
    [Benchmark]
    public void Feed8KPacketsIn512ByteSlices() => _session.Emit(BenchmarkPayloads.Plain8K);

    /// <summary>8 KiB of CSI/OSC-heavy data — parser work dominates the lock scope.</summary>
    [Benchmark]
    public void FeedEscapeHeavy8K() => _session.Emit(BenchmarkPayloads.EscapeHeavy8K);

    /// <summary>Cost of the interlocked dirty-flag consume (the 16 ms paint gate).</summary>
    [Benchmark]
    public bool ConsumeDirtyFlag() => _bridge.ConsumeDirty();
}
