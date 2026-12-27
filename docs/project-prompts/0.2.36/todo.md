# 0.2.36 TODO - Dev tooling consolidation + Linux parity collector refresh

Source: user request in this session (2026-12-27) based on committed `0.2.35` (`16b6df6`, tag `v0.2.35`).

Scope rule: this source work item is the only scope of this version (no unrelated fixes/features).

Status: complete (T1-T5 done, verified, tagged `v0.2.36`).

- [x] T1 Baseline + version docs (confirm 0.2.35 baseline green; spec/plan/todo/decision log).
- [x] T2 Include hardened `tools/dev-lib/collect-linux-parity.ps1` (0.2.35 tooling sync + probing/parsing/redaction hardening) and sync active Linux docs.
- [x] T3 Refresh `tools/dev.ps1` / `_common.ps1` / `dev-commands.md` with alphabetically sorted command catalog in help and dispatcher alignment.
- [x] T4 Move `quality-report.ps1` and `check-skipped-tests.ps1` into `tools/dev-lib/`, wire `quality-report`, `check-skipped-tests` (and clean up legacy `tools/glyph-audit.ps1`) as `dev.ps1` commands; update docs/justfile.
- [x] T5 Final verification, bump `Directory.Build.props` to `0.2.36`, update `AGENTS.md`/`docs/changelog.md`, record outcomes, commit and tag `v0.2.36`.
