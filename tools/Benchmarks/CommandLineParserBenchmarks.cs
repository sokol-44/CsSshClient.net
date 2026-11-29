using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Jobs;
using LightSshClient.Core.CommandLine;

namespace LightSshClient.Benchmarks;

/// <summary>
/// Repeated parse of the 0.1.3 switch matrix (flags, -o precedence, ciphers,
/// verbosity) plus minimal and rejected invocations. Pure BCL string work —
/// useful as a low-noise reference point for the other suites.
/// </summary>
[MemoryDiagnoser]
[SimpleJob(RuntimeMoniker.Net10_0, launchCount: 1, warmupCount: 3, iterationCount: 10)]
public sealed class CommandLineParserBenchmarks
{
    private static readonly string[] FullMatrix =
    [
        "-l", "alice", "-p", "2222", "-i", "C:\\keys\\id_ed25519",
        "-c", "aes256-gcm@openssh.com,chacha20-poly1305@openssh.com",
        "-o", "HostName=rig.example", "-o", "StrictHostKeyChecking=accept-new",
        "-o", "KeepAlive=0", "-o", "ConnectTimeout=15", "-vv", "target.example"
    ];

    private static readonly string[] Minimal = ["target.example"];

    private static readonly string[] RejectedUnsupported = ["-A", "target.example"];

    /// <summary>Full supported switch matrix with all value-taking flags.</summary>
    [Benchmark(Baseline = true)]
    public bool ParseFullMatrix() => CommandLineParser.TryParse(FullMatrix, out _, out _);

    /// <summary>Bare positional host — the common quick-connect form.</summary>
    [Benchmark]
    public bool ParseMinimal() => CommandLineParser.TryParse(Minimal, out _, out _);

    /// <summary>Early rejection path for an explicitly unsupported OpenSSH switch.</summary>
    [Benchmark]
    public bool ParseRejectedSwitch() => CommandLineParser.TryParse(RejectedUnsupported, out _, out _);
}
