# 0.1.20 Plan - BenchmarkDotNet micro-benchmarks

Source spec: `docs/project-prompts/0.1.20-add-benchmarking.md`. Scope: dev tooling only; no product code, no `.slnx`, no test-gate changes.

## Overview

Standalone Release-only BenchmarkDotNet harness for isolated hot paths (TerminalBridge feed, XtermEngine parse, CommandLineParser, JsonSessionStorage). Complements 0.1.19 profiling with repeatable numbers; records baseline only, never silently rewrites code.

## Architecture decisions

- `tools/Benchmarks/LightSshClient.Benchmarks.csproj` (net10.0, Exe), `BenchmarkDotNet` pinned **0.15.8** (latest stable on nuget.org; 0.16.0-preview.2 excluded); install step documented as `dotnet add package BenchmarkDotNet --version 0.15.8`.
- Project refs Core + Ssh + Terminal; no Desktop/Avalonia refs (avoids UI startup). Project stays OUT of `LightSshClient.slnx`.
- Shared config: `[MemoryDiagnoser]`, `[SimpleJob(RuntimeMoniker.Net10_0, launchCount: 1, warmupCount: 3, iterationCount: 10)]`; `BenchmarkSwitcher` for `--filter` / `--list flat` / `--artifacts`. Counts explicit to keep runs bounded and documented.
- Root `Directory.Build.props` applies (`TreatWarningsAsErrors=true`); benchmark code kept warning-free.
- `BenchmarkDotNet.Artifacts/` already gitignored globally; raw artifacts stay there, committed baseline table in `docs/prompt/0.1.20/results.md`.
- TerminalBridge has no public `Feed`: drive it through a fake `ISshSession` raising `DataReceived` (same synchronous path as production). XtermEngine suites use `SimpleTerminalDelegate`.
- Any perf finding → separate 0.1.x increment with before/after + rig/fuzz rerun; no vendor semantic edits here.

## Tool syntax verification (DeepWiki MCP + context7, 2026-11-24)

- Repo `dotnet/BenchmarkDotNet`: pages 2.2/2.3/4.4; `dotnet run -c Release --project <csproj> -- --filter '*' --list flat --artifacts <path>`; `--` separates `dotnet run` args from BDN args; `--filter` glob quoted.
- `[SimpleJob(launchCount: ..., warmupCount: ..., iterationCount: ...)]` named args valid; `BenchmarkRunner.Run<T>()` / `BenchmarkSwitcher.FromAssembly(...).Run(args)`.
- BDN rejects non-Release builds; default exporters: CSV/HTML/Markdown under `BenchmarkDotNet.Artifacts/results`; header carries SDK/CPU/OS.
- Note: master-branch context7 snippets show a string-moniker `SimpleJobAttribute` overload (post-0.15.8); pin 0.15.8 uses `RuntimeMoniker.Net10_0` — verified by compiling the project.
- NuGet flat-container index confirms 0.15.8 stable, 0.16.0-preview.1/.2 preview.

## Task list

- T1 Plan + tool/version verification (this file, `todo.md`).
- T2 Standalone project + BDN config; verify build compiles with pinned 0.15.8 and out of solution.
- T3 Four suites: TerminalBridge feed (512 B slices vs 8 KB chunks), XtermEngine (CSI/OSC-heavy + 0.1.7 replay payloads), CommandLineParser (0.1.3 matrix), JsonSessionStorage (large known_hosts load/save).
- T4 Release baseline run; save exact command, environment (SDK 10.0.404, CPU, OS), allocs/op + mean table to `results.md`.
- T5 Docs (`docs/references.md`, `docs/README.md`, `AGENTS.md`) + gates (`dotnet build`/`dotnet test` Debug green, `.slnx` unchanged).

## Checkpoints

- After T2: `dotnet build tools/Benchmarks/... -c Release` green; solution unchanged.
- After T3: `--list flat` enumerates all benchmarks.
- After T5: baseline committed; Debug build + full test suite green.

## Risks

| Risk | Mitigation |
|---|---|
| BDN 0.15.8 API drift vs master docs (`RuntimeMoniker` removal) | Compile-check against pinned package; no preview packages. |
| BDN child-process/toolchain failure on Windows | Release-only, explicit job counts, `--list flat` smoke test before full run. |
| Disk-I/O benchmarks (JSON) noisy | Record as baseline only; no code changes from results. |
| Benchmark project accidentally enters gates | Keep out of `.slnx`; build/test commands target the solution explicitly. |
| Stale/mis-triaged results | Commit exact command + environment + raw artifact paths in `results.md`. |

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.
