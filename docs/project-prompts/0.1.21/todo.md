# 0.1.21 Tasks - static analysis + formatting

## T1 Plan + tool syntax/version verification
Status: [x]
Acceptance: `plan.md` + this file exist with DeepWiki/context7/official-CLI evidence; CLI 1.0.1 installed off-PATH (fallback path known); `dotnet format` 10.0.404 present; analyzers 5.0.1 pairing with CLI 1.0.1 verified against NuGet + analyze run (deviation recorded if incompatible); `docs/prompt/0.1.21/` was absent (no plan overwritten).
Verify: file contents present; `dotnet tool list -g`; `dotnet format --version`; resolved `roslynator.exe` path exists.
Dependencies: None. Scope: S (2 files).
Files: `docs/prompt/0.1.21/plan.md`, `docs/prompt/0.1.21/todo.md`.
Commit: `Milestone 0.1.21 - T1 plan and verify analyzer tool syntax`

## T2 Analyzers package + triage-safe scoped config
Status: [x]
Acceptance: root `Directory.Build.props` gains `Roslynator.Analyzers` pinned version with `PrivateAssets=all`; new root `.editorconfig` sets `dotnet_analyzer_diagnostic.category-roslynator.severity = silent` globally and `none` in `[src/LightSshClient.Terminal/XtermEngine/**/*.cs]`; no IDE/style keys; Terminal csproj vendor settings unchanged.
Verify: `dotnet build LightSshClient.slnx -c Debug` green; `roslynator analyze LightSshClient.slnx --severity-level hidden --file-log <tmp>` lists RCS IDs; `git diff --name-only -- src/LightSshClient.Terminal/XtermEngine/` empty.
Dependencies: T1. Scope: S (2 files).
Files: `Directory.Build.props`, `.editorconfig`.
Commit: `Milestone 0.1.21 - T2 add scoped Roslynator analyzers in triage mode`

## T3 Analysis + format-check scripts
Status: [x]
Acceptance: `tools/analyze.ps1` resolves CLI (PATH → `%USERPROFILE%\.dotnet\tools\roslynator.exe`), runs `analyze LightSshClient.slnx` with `--file-log`/`--file-log-verbosity`/`--severity-level`, supports `-Triage` (exit 1 non-fatal) and `-Gate` (exit 0 required), tees output into `docs/prompt/0.1.21/`; `tools/format-check.ps1` runs `dotnet format LightSshClient.slnx --verify-no-changes --severity warn --include <OUR paths> --exclude src/LightSshClient.Terminal/XtermEngine/** stash/** --verbosity minimal` from repo root; script comments state vendor-pristine rationale before any include omission.
Verify: `-Triage` produces non-empty report; `-Gate` reports firings without throwing; format script completes and reports would-change files (fixes deferred to T6); no files rewritten by verify runs (`git status` diff limited to scripts/reports).
Dependencies: T1, T2. Scope: M (2 files + generated reports).
Files: `tools/analyze.ps1`, `tools/format-check.ps1`.
Commit: `Milestone 0.1.21 - T3 add analyze and format-check wrappers`

## T4 Triage + fix firings (Core/Ssh/Desktop)
Status: [x]
Acceptance: `docs/prompt/0.1.21/analysis-triage.md` records every RCS ID/location with disposition (fixed or suppressed + justification comment); zero unresolved firings on Core/Ssh/Desktop at `--severity-level hidden`; no edits to `Terminal/XtermEngine/`; no behavior/UI change. If the fix set exceeds ~5 files, split into additional Tx tasks before editing (task-sizing rule); each gets its own commit.
Verify: Debug build green at `silent`; `dotnet test LightSshClient.slnx --no-build` green; vendor diff empty.
Dependencies: T2, T3. Scope: M (report + fixes in `src/LightSshClient.Core`, `src/LightSshClient.Ssh`, `src/LightSshClient.Desktop`).
Files: `docs/prompt/0.1.21/analysis-triage.md`, touched OUR source files as triage dictates.
Commit: `Milestone 0.1.21 - T4 triage and fix Roslynator firings`

## T5 Enable zero-warning analyzer gate
Status: [x]
Acceptance: `.editorconfig` category severity flipped to `warning` for enabled scope (Core/Ssh/Desktop); deferred rules scoped `none` with inline justification + rows in new `docs/todo/todo-static-analysis.md`; Terminal/tests stay excluded with documented reason; gap register indexed later in T7.
Verify: `dotnet build LightSshClient.slnx -c Debug` 0 warnings/errors; `tools/analyze.ps1 -Gate` exit 0; `dotnet test LightSshClient.slnx --no-build` green.
Dependencies: T4. Scope: S (2 files).
Files: `.editorconfig`, `docs/todo/todo-static-analysis.md`.
Commit: `Milestone 0.1.21 - T5 enable Roslynator build gate`

## T6 Format gate on OUR code
Status: [x]
Acceptance: `tools/format-check.ps1` exit 0; any would-change files in included OUR paths fixed via targeted `dotnet format` runs with explicit vendor exclusions or justified in `docs/prompt/0.1.21/format-report.md`; `format-report.md` contains exact command, exit code, and `git status`/`git diff` proof that `XtermEngine/` and `stash/` are untouched.
Verify: format-check exit 0; vendor diff empty; Debug build + tests green after any formatting edits.
Dependencies: T3, T5. Scope: S–M (report + targeted formatting edits).
Files: `docs/prompt/0.1.21/format-report.md`, touched OUR files from targeted format.
Commit: `Milestone 0.1.21 - T6 adopt dotnet format verify gate`

## T7 Docs + final verification
Status: [x]
Acceptance: `docs/references.md` detailed Roslynator/dotnet-format sections (syntax, exit codes, config limitations, PATH gotcha) added to existing inventory rows; `docs/README.md` indexes `prompt/0.1.21/` + `todo-static-analysis.md`; `AGENTS.md` current state updated to 0.1.21 complete; `docs/prompt/0.1.21/report.md` records commands/results; gap register complete.
Verify: `dotnet build LightSshClient.slnx -c Debug`; `dotnet test LightSshClient.slnx --no-build`; rig via `tools/RigProbe` green (expected 39/39; exact invocation from `tools/RigProbe/Program.cs`); no UI/behavior change; vendor diff empty.
Dependencies: T5, T6. Scope: M (4 docs files).
Files: `docs/references.md`, `docs/README.md`, `AGENTS.md`, `docs/prompt/0.1.21/report.md`.
Commit: `Milestone 0.1.21 - T7 document tools and verify gates`

## Checkpoint: Foundation (after T2)
- [ ] Build green; analyzers loaded in hidden severity; vendor pristine.

## Checkpoint: Analyzer gate (after T5)
- [ ] Zero firings enabled; build + tests green.

## Checkpoint: Complete (after T7)
- [ ] Format gate clean; vendor diff empty; all gates green; docs updated.

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.
