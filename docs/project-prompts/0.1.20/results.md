# 0.1.20 Release baseline - BenchmarkDotNet

Date: 2026-11-24. Run: exit 0, 13 benchmarks, global total 00:03:24 (204.23 s). Raw artifacts: gitignored `BenchmarkDotNet.Artifacts/results/` (4 × CSV + GitHub Markdown + HTML, 12 files).

## Exact command

`dotnet run -c Release --project tools/Benchmarks/LightSshClient.Benchmarks.csproj -- --filter '*'`

Discovery check: `dotnet run -c Release --project tools/Benchmarks/LightSshClient.Benchmarks.csproj -- --list flat` (13 names, all suites).

Build check: `dotnet build tools/Benchmarks/LightSshClient.Benchmarks.csproj -c Release` — 0 warnings / 0 errors.

## Environment (from BDN report header)

```
BenchmarkDotNet v0.15.8, Windows 10 (10.0.19045.7846/22H2/2022Update)
Intel Core i7-4600M CPU 2.90GHz (Haswell), 1 CPU, 4 logical and 2 physical cores
.NET SDK 10.0.404
[Host]    : .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3
Job-BMPORG: .NET 10.0.15 (10.0.15, 10.0.1526.53008), X64 RyuJIT x86-64-v3
GC = Concurrent Workstation
```

Job: `Runtime=.NET 10.0`, `IterationCount=10`, `LaunchCount=1`, `WarmupCount=3` (`[SimpleJob(RuntimeMoniker.Net10_0, launchCount: 1, warmupCount: 3, iterationCount: 10)]`), `[MemoryDiagnoser]`. Power plan set to High performance during the run and reverted afterwards by BDN.

## Baseline tables (verbatim from the four BDN GitHub Markdown reports)

### CommandLineParserBenchmarks

| Method | Mean | Error | StdDev | Ratio | Gen0 | Allocated |
|---|---:|---:|---:|---:|---:|---:|
| ParseFullMatrix | 1,087.99 ns | 84.333 ns | 55.781 ns | 1.00 | 0.5188 | 1088 B |
| ParseMinimal | 79.63 ns | 5.042 ns | 3.335 ns | 0.07 | 0.1224 | 256 B |
| ParseRejectedSwitch | 95.78 ns | 6.901 ns | 4.565 ns | 0.09 | 0.1836 | 384 B |

### JsonSessionStorageBenchmarks (2,000-entry `known_hosts.json`, isolated temp dir)

| Method | Mean | Error | StdDev | Ratio | Gen0 | Gen1 | Allocated |
|---|---:|---:|---:|---:|---:|---:|---:|
| LoadLargeKnownHosts | 4.630 ms | 0.1613 ms | 0.1067 ms | 1.00 | 179.6875 | 109.3750 | 837.12 KB |
| SaveProfiles | 1.410 ms | 0.1665 ms | 0.1101 ms | 0.30 | 1.9531 | - | 6.35 KB |
| SaveKnownHostUpsert | 25.211 ms | 1.1103 ms | 0.7344 ms | 5.45 | 218.7500 | 62.5000 | 876.15 KB |

### TerminalBridgeBenchmarks (fake ISshSession → DataReceived → 512 B slices under lock)

| Method | Mean | Error | StdDev | Ratio | Gen0 | Allocated |
|---|---:|---:|---:|---:|---:|---:|
| Feed512BytePacket | 10,336.919 ns | 801.9980 ns | 530.4720 ns | 1.002 | 0.3204 | 680 B |
| Feed8KPacketsIn512ByteSlices | 180,972.368 ns | 39,024.3214 ns | 25,812.1724 ns | 17.550 | 4.8828 | 10,280 B |
| FeedEscapeHeavy8K | 777,875.977 ns | 101,079.6142 ns | 66,857.9064 ns | 75.434 | 78.1250 | 163,416 B |
| ConsumeDirtyFlag | 6.326 ns | 0.4391 ns | 0.2904 ns | 0.001 | - | 0 B |

### XtermEngineBenchmarks (direct `Terminal.Feed`, 80x24)

| Method | Mean | Error | StdDev | Ratio | Gen0 | Gen1 | Gen2 | Allocated |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| ParsePlain8K | 149.2 us | 8.95 us | 5.32 us | 1.00 | 4.3945 | - | - | 9.19 KB |
| ParseEscapeHeavy8K | 766.3 us | 52.29 us | 34.59 us | 5.14 | 75.1953 | - | - | 154.73 KB |
| ParseCrashReplays | 8,545.3 us | 751.95 us | 497.37 us | 57.35 | 2921.8750 | 2718.7500 | 843.7500 | 17,846.48 KB |

## Notes

- `ParseCrashReplays` feeds 12 committed `tools/fuzz-findings/terminal/crash-*` byte payloads per op (annotation `*.txt` excluded); very high allocation is dominated by those pathological inputs, not by normal traffic.
- `ParsePlain8K`: BDN removed 1 outlier (169.27 us); N=9. All other suites N=10.
- `ConsumeDirtyFlag` has no allocation; `FeedEscapeHeavy8K` shows escape-density cost (~75× plain) and is the main candidate for any *separate* optimization increment.
- Benchmarks measure isolated hot paths only; no product code was changed and no vendor semantics were touched. Any optimization needs before/after numbers plus a full rig/fuzz rerun in its own 0.1.x increment.

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.
