# Tools

Additional helper scripts that are not integral part of the product.
All top-level `*.ps1` scripts now live in `tools/dev-lib/` (0.1.28);
`tools/dev.ps1` is the thin dispatcher. See
[`docs/development/dev-commands.md`](../development/dev-commands.md) for command
line syntax, switches, examples and per-command help.

- `tools/dev.ps1` - unified dev commands
  (build/fuzz/profile/bench/analyze/format/clean/test/install-hooks).
- `tools/dev-lib/` - shared helpers (`_common.ps1`), per-command modules and
  standalone tools: `fuzz-campaign.ps1`, `fuzz-all.ps1`, `fuzz-repro.ps1`,
  `profile-capture.ps1`, `analyze-cli.ps1`, `format-check.ps1`, `publish.ps1`,
  `audit.ps1`, `collect-linux-parity.ps1` (Debian 13 setup checklist).
- `tools/.fuzz/`, `tools/.profile/`, `tools/.analysis/` - gitignored campaign /
  capture artifacts. Config stays in `tools/fuzz-config.json`,
  `tools/fuzz-targets.json`, `tools/test-groups.json`.
- `tools/Benchmarks/` - BenchmarkDotNet harness (standalone, Release-only, not in `.slnx`).
- `Collect-LinuxBuildParityInfo.ps1` (in this directory) - collects Windows host state and generates a Debian 13 build/test environment setup checklist (run on Windows).

All are dev-only tooling; none is part of the shipped application.
