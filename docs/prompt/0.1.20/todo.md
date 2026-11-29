# 0.1.20 Tasks

## T1 Plan + tool/version verification
Status: [x]
Acceptance: `plan.md` + this file exist; DeepWiki/context7 syntax evidence recorded; NuGet 0.15.8 stable confirmed; no pre-existing plan overwritten (`docs/prompt/0.1.20/` was absent).
Verify: file contents present; pinned version verified against nuget.org flat-container index.
Commit: `Milestone 0.1.20 - T1 plan and verify benchmark tool syntax`

## T2 Standalone benchmark project
Status: [ ]
Acceptance: `tools/Benchmarks/LightSshClient.Benchmarks.csproj` net10.0/Exe, `BenchmarkDotNet` 0.15.8, refs Core+Ssh+Terminal, no Desktop/Avalonia; out of `LightSshClient.slnx`; `Program.cs` uses `BenchmarkSwitcher` + shared `[MemoryDiagnoser]`/`[SimpleJob(RuntimeMoniker.Net10_0, ...)]` config with documented counts.
Verify: `dotnet build tools/Benchmarks/LightSshClient.Benchmarks.csproj -c Release` green; `dotnet run -c Release --project tools/Benchmarks/LightSshClient.Benchmarks.csproj -- --list flat` succeeds; slnx unchanged.
Commit: `Milestone 0.1.20 - T2 add standalone benchmark project`

## T3 Benchmark suites
Status: [ ]
Acceptance: TerminalBridge feed (512 B vs 8 KB via fake ISshSession), XtermEngine parse (CSI/OSC-heavy + committed 0.1.7 crash payloads), CommandLineParser (0.1.3 switch matrix), JsonSessionStorage (large known_hosts load/save with temp dir); all suites `[Benchmark]`-annotated; no product-code edits.
Verify: `--list flat` enumerates all benchmarks; Release compile green.
Commit: `Milestone 0.1.20 - T3 add four benchmark suites`

## T4 Release baseline
Status: [ ]
Acceptance: `docs/prompt/0.1.20/results.md` contains exact command, environment (SDK 10.0.404, CPU, OS), warmup/iteration counts, mean/ns + alloc/op table from an actual Release run; raw artifacts under gitignored `BenchmarkDotNet.Artifacts/`.
Verify: BDN exit 0; CSV/Markdown reports non-empty; results table transcribed from that run.
Commit: `Milestone 0.1.20 - T4 record release baseline`

## T5 Docs + gates
Status: [ ]
Acceptance: `docs/references.md` inventory + detailed BenchmarkDotNet section, `docs/README.md` index, `AGENTS.md` current state updated; no optimization bundled; Debug build + full test suite green.
Verify: `dotnet build LightSshClient.slnx -c Debug`; `dotnet test LightSshClient.slnx --no-build`; `git diff LightSshClient.slnx` empty.
Commit: `Milestone 0.1.20 - T5 document tool and verify gates`

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.
