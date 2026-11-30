# 0.1.32 — Remove stash PPK adapter

Source: `docs/project-prompts/0.1.32-remove-stash-ppk-adapter.md`
Status: complete (2026-11-30); report: `docs/project-prompts/0.1.32/report.md`

## T1 — Delete prototype + version bump [x]
* `Directory.Build.props`: `<Version>` 0.1.31 → 0.1.32.
* `git rm -r stash/ppk-adapter/` (5 files; vector preserved in tests).
* Acceptance: `Test-Path stash` = false; no edits in `src/`, `tests/`, `.slnx`.
* Commit: `Milestone 0.1.32 - T1 remove stash adapter and bump version`.

## T2 — Purge dev tooling references [x]
* `tools/dev-lib/format-check.ps1`: remove L7 comment + L43 `./stash/` exclusion; keep vendor rationale + `XtermEngine/` exclusion.
* Acceptance: `git grep -n stash tools/` → 0.
* Commit: `Milestone 0.1.32 - T2 purge stash from dev tooling`.

## T3 — Purge active docs / instructions [x]
* `AGENTS.md`, `.opencode/instructions/architecture.md`, `docs/references.md`, `docs/development/dev-commands.md`: drop `stash/` pointers; keep native-parsing facts.
* Acceptance: no live `stash/` references in active docs.
* Commit: `Milestone 0.1.32 - T3 purge stash from active docs`.

## T4 — Purge historical records [x]
* `docs/changelog.md`, `docs/project-prompts/0.1.0/{02,05,06}*.md`, all 0.1.21/0.1.22 files: drop `stash/ppk-adapter/` path pointer; preserve historical native-parsing fact; where needed use "(prototype removed in 0.1.32)".
* Acceptance: `git grep -n "stash/ppk-adapter"` → 0.
* Commit: `Milestone 0.1.32 - T4 purge stash from historical docs`.

## T5 — Verification + status sync [x]
* Build/test/format/grep gates from prompt §6; add 0.1.32 changelog entry; sync this file; task report.
* Acceptance: all §6 criteria pass; all `Tx` marked `[x]`; changelog 0.1.32 present.
* Commit: `Milestone 0.1.32 - T5 final verification and task status sync`.

## Checkpoint: after T2
- [x] stash dir gone, tooling clean, version bumped.

## Checkpoint: after T5
- [x] Build 0 warnings; tests green (644); format exit 0; `XtermEngine/` untouched.
