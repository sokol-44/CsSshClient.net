### Additional Free / Open-Source Tools (Filtered to Environment)

| Tool | License / Cost | Purpose & Fit | Limitations & Environment Fit |
| --- | --- | --- | --- |
| **PerfView** | MIT (open source) | Deep `.nettrace` CPU call-stack, GC heap, and allocation analysis produced by `dotnet-trace`. | Windows-focused GUI/CLI; pairs directly with existing `dotnet-trace` `10.0.750501` artifacts on the Windows host.

 |
| **BenchmarkDotNet** | MIT (open source) | Micro-benchmarking isolated `TerminalBridge` / `XtermEngine` / `CommandLineParser` / `JsonSessionStorage` hot paths.

 | Keep in a standalone benchmark project (not `.slnx` test gates); run in `Release` mode on Windows; can increase build/run time if run on every edit. |
| **Roslynator (`Roslynator.Analyzers` / `Roslynator.DotNet.Cli`)** | Apache-2.0 (open source) | Extra static-analysis rules and CLI inspection/fixes alongside local Roslyn analyzers.

 | Runs locally via NuGet/CLI without CI; must stay compatible with `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`.

 |
| **`dotnet-gcdump` / `dotnet-dump**` | MIT (.NET diagnostic global tools) | Lightweight heap snapshots (`gcdump`) and lock/thread inspection (`dump`) on Windows/Linux processes. | `dotnet-dump` pauses the target process briefly during capture; use only during local profiling/stress runs, not automated test gates. |
| **SpeedScope** | MIT (open source) | Flamegraph / left-heavy viewer for `.nettrace` / profile traces. | Great for inspecting `dotnet-trace` captures from `cat`/`yes`/urandom stress runs without commercial profilers.

 |
| **`dotnet format`** | MIT (built into .NET SDK) | Deterministic code-style and analyzer formatting check/fix locally (`--verify-no-changes` or targeted scope). | Avoid running blind repo-wide sweeps across vendored `XtermEngine/` files so upstream/pristine vendor files stay untouched.

 |
