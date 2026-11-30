# 0.1.32 — task report

Date: 2026-11-30
Scope: stash prototype removal + full stale-reference cleanup. No product/UI/test-asset change.

## Tasks
- T1 [x] `Directory.Build.props` 0.1.31 → 0.1.32; `git rm -r stash/ppk-adapter/` (5 files); empty `stash/` dir removed. Commit `ae8d0d8`.
- T2 [x] `tools/dev-lib/format-check.ps1`: `./stash/` exclusion + comment removed; vendor-pristine rationale retained. Commit `ae1b384`.
- T3 [x] `AGENTS.md`, `.opencode/instructions/architecture.md`, `docs/references.md`, `docs/development/dev-commands.md`: `stash/` pointers dropped. Commit `9197cac`.
- T4 [x] historical docs purged: `docs/changelog.md`, `docs/project-prompts/0.1.0/{02,05,06}*.md`, 0.1.21 plan/todo/report/format-report + root spec, both 0.1.22 specs. Two comment-only references in `tests/CsSshClient.Ssh.Tests/OpenSshKeyLoadingTests.cs` updated (broken pointer → no pointer; no behavior change). Commit `ca6b192`.
- T5 [x] verification + changelog/AGENTS current-state sync. This report.

## Verification
- `Test-Path stash` → False.
- `git grep -n 'stash/ppk-adapter'` excluding 0.1.32 spec artifacts → matches only explicit 0.1.32 removal notes (`AGENTS.md:11`, `docs/changelog.md:40`); zero live references. `docs/exes-env.md:102` "stash" is the git subcommand, not a path.
- `git grep -ni stash -- tools/` → exit 1 (zero matches).
- `dotnet build CsSshClient.slnx -c Debug` → Build succeeded, 0 Warning(s), 0 Error(s) (1:27).
- `dotnet test CsSshClient.slnx --no-build` → all green: Core 87, Terminal 373, Desktop 79, Ssh 105 = **644 passed, 0 failed, 0 skipped**.
- `pwsh -NoProfile -File tools/dev.ps1 format` → `exit-code: 0`, `FORMAT CHECK: clean`; command no longer contains `./stash/`; `XtermEngine/` still excluded. Log: `tools/.analysis/logs/format-20261130-090834.log`.
- `git diff --name-only -- src/CsSshClient.Terminal/XtermEngine/` → empty.
- `git status --short` → only intended docs modified at time of check.

## Acceptance outcome
All §6 criteria pass. No tag created (0.1.32 remains in development).
