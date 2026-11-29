# Tools

Additional helper scripts that are not integral part of the product.

- `tools/dev.ps1` - unified dev commands (build/fuzz/profile/bench/analyze/format/clean/test).
- `tools/fuzz*.ps1`, `tools/fuzz/` - hostile-input fuzzing (SharpFuzz/libFuzzer).
- `tools/profile.ps1` - profiling captures (dotnet-trace/counters/gcdump/dump/PerfView/SpeedScope).
- `tools/analyze.ps1`, `tools/format-check.ps1` - static-analysis/format gates.
- `tools/publish.ps1` - self-contained publish helper.
- `tools/Benchmarks/` - BenchmarkDotNet harness (standalone, Release-only, not in `.slnx`).
- `Collect-LinuxBuildParityInfo.ps1` (in this directory) - collects Windows host state and generates a Debian 13 build/test environment setup checklist (run on Windows).

All are dev-only tooling; none is part of the shipped application.
