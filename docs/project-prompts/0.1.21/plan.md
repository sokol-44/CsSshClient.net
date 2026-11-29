# 0.1.21 Plan - Roslynator static analysis + dotnet format gate

Source spec: `docs/project-prompts/0.1.21-add-static-analysis-and-formatting.md`. Scope: dev tooling only; no product code behavior/UI change, no CI. Complements 0.1.12 (Roslyn CA rules, dependency audit) with a second analyzer ruleset + deterministic style gate. Every firing triaged before enablement (`TreatWarningsAsErrors=true` turns warnings into build errors).

## Overview

Add `Roslynator.Analyzers` to the build, scope it so vendored XtermSharp stays pristine, run CLI analysis in triage mode to inventory all RCS firings on Core/Ssh/Desktop, fix or justify-suppress each, then enable as a zero-warning gate. Add `tools/analyze.ps1` (CLI wrapper) and `tools/format-check.ps1` (`dotnet format --verify-no-changes` on OUR code only), with explicit vendor exclusions and git-diff proof that `XtermEngine/` was never touched.

## Tool syntax verification (DeepWiki MCP + context7 + official CLI docs, 2026-11-24)

- Roslynator CLI installed globally: `roslynator.dotnet.cli 1.0.1` (`dotnet tool list -g`). NOT on this shell's PATH — resolve `%USERPROFILE%\.dotnet\tools\roslynator.exe` fallback (same `Resolve-Tool` pattern as `tools/profile.ps1`).
- CLI 1.0.1 requires SDK 8/9/10, targets Roslyn 5.0; exit codes: 0 = no diagnostics, 1 = diagnostics found, 2 = error/canceled. Analyze/fix require a prior build. CLI ships NO analyzers — must be referenced as NuGet packages or passed with `--analyzer-assemblies`.
- `roslynator analyze <PROJECT|SOLUTION> [--file-log <FILE>] [--file-log-verbosity q|m|n|d|diag] [--include <GLOB>] [--exclude <GLOB>] [--projects <NAME>] [--ignored-projects <NAME>] [--severity-level hidden|info|warning|error] [--supported-diagnostics <ID>] [--ignored-diagnostics <ID>] [-o <FILE> [--output-format xml|sarif|gitlab]] [-v <LEVEL>]`. Multiple glob/ID values are separate args.
- `roslynator fix <PROJECT|SOLUTION>` adds `--fix-scope project|document`, `--max-iterations`, `--batch-size`, `--diagnostic-fix-map`, `--format`; same `--include`/`--exclude`/`--severity-level` controls.
- Build-time config must use `.editorconfig`: `dotnet_analyzer_diagnostic.category-roslynator.severity` and `dotnet_diagnostic.<ID>.severity` with values `default|none|silent|suggestion|warning|error`. `.roslynatorconfig` (`roslynator_analyzers.enabled_by_default`) is VS/VS Code extension-only — NOT a build gate.
- `dotnet format` SDK-integrated 10.0.404 (`10.0.404-servicing.26529.119+...`). Form: `dotnet format [<PROJECT|SOLUTION>] [options]`; subcommands `whitespace|style|analyzers` (root = all three). `--verify-no-changes` sets `ChangesAreErrors=true`, `SaveFormattedFiles=false`: no source writes; exit 0 clean, 2 would-change (1 unhandled, 3 no MSBuild, 4 no dotnet CLI). `--include`/`--exclude` take lists of relative paths, globbing supported, folder paths must end with a directory separator; `--severity info|warn|error`; `--verbosity q|m|n|d|diag`. `--report`/`--binarylog` still write output; do not enable `--include-generated`.
- DeepWiki gotchas: `dotnet/roslynator` is the indexed repo (`JosefPihrt/Roslynator` redirects, no index under old name); `dotnet/format` development moved to `dotnet/sdk`. DeepWiki/context7 excerpts did not include full CLI option pages; exact option lists verified against the official CLI docs pages (`josefpihrt.github.io/docs/roslynator/cli/commands/analyze`, `.../fix`) rather than guessed.
- Version pairing: spec pins analyzers 5.0.1 with CLI 1.0.1; DeepWiki notes upstream `src/Directory.Build.props` currently uses `RoslynatorAnalyzersPackageReferenceVersion=4.12.11`. T1 must confirm 5.0.1 restores and loads under CLI 1.0.1 (NuGet flat-container index + actual analyze run); if incompatible, pin the nearest compatible version and record the deviation.

## Architecture decisions

- `Roslynator.Analyzers` PackageReference in root `Directory.Build.props` with `PrivateAssets=all` (dev-only analyzer, not shipped). Triage period: root `.editorconfig` sets `dotnet_analyzer_diagnostic.category-roslynator.severity = silent` so `TreatWarningsAsErrors=true` stays green; configured rules are still visible to CLI via `--severity-level hidden`. Enable by flipping to `warning` only after T4 produces zero firings.
- Exclusion boundary: root `.editorconfig` section `[src/LightSshClient.Terminal/XtermEngine/**/*.cs]` pins severity `none`; Terminal project stays `Nullable=disable`, `TreatWarningsAsErrors=false`, `NoWarn` list intact; own Terminal files (`Input/KeyMapper.cs`, `Bridge/TerminalBridge.cs`, `Bridge/SearchMatchInfo.cs`, `Controls/TerminalControl.cs`) participate in the format gate but Roslynator stays off for the whole Terminal project (documented scope decision). Never edit `Terminal/XtermEngine/` for style/debug output.
- Root `.editorconfig` carries ONLY Roslynator severity keys — no IDE/style settings — so `dotnet format` behavior is not silently changed project-wide.
- `tools/analyze.ps1`: two modes. `-Triage` tolerates exit 1 (diagnostics found = expected) and tees full output + file log into `docs/prompt/0.1.21/`; `-Gate` requires exit 0. Resolves CLI from PATH then `%USERPROFILE%\.dotnet\tools\roslynator.exe`.
- `tools/format-check.ps1`: runs from repo root, `dotnet format LightSshClient.slnx --verify-no-changes --severity warn --include <OUR paths> --exclude src/LightSshClient.Terminal/XtermEngine/** stash/** --verbosity minimal`. Script comments state the vendor-pristine rationale BEFORE any `--include` omission; `--exclude` is belt-and-braces even if the include list already omits vendor code.
- Deferred rules/scope go to `docs/todo/todo-static-analysis.md` gap register with per-ID justification (0.1.12 suppression policy); every suppressed diagnostic carries an inline justification comment.
- Reports: `docs/prompt/0.1.21/analysis-triage.md` (all firings + disposition), `format-report.md` (exact command, exit code, vendor `git status`/`git diff` proof). No raw tool artifacts committed.
- Following 0.1.12 precedent (243 deferred CA errors, mostly naming): triage Core/Ssh/Desktop first; tests stay at `none` until those are clean, then evaluate — do not block the gate on test-project noise.

## Task list

- T1 Plan + tool syntax/version verification (this file, `todo.md`; DeepWiki/context7/official docs evidence; version pairing check).
- T2 Add analyzers package + triage-safe scoped `.editorconfig` (no severity flip yet).
- T3 Add `tools/analyze.ps1` + `tools/format-check.ps1` wrappers.
- T4 Triage all Roslynator firings on Core/Ssh/Desktop; fix or justify-suppress; record report.
- T5 Enable zero-warning analyzer gate; gap register for deferred rules.
- T6 Run `dotnet format --verify-no-changes` gate on OUR code; fix/justify deviations; prove vendor untouched.
- T7 Docs + full verification gates (build, tests, rig); final report.

## Checkpoints

- After T2: Debug build green, analyzers loaded (`--severity-level hidden` lists RCS IDs), no vendor diff.
- After T5: analyzer-enabled Debug build 0 warnings/errors; `analyze.ps1 -Gate` exit 0; unit suite green.
- After T7: format gate clean; vendor diff empty; build + tests + rig green; docs/index/gap register updated.

## Risks

| Risk | Impact | Mitigation |
|---|---|---|
| `TreatWarningsAsErrors=true` + firing flood breaks build | High | Triage at `silent`; flip to `warning` only at zero firings; per-rule defers justified in gap register. |
| Roslynator CLI not on PATH | Med | Explicit `%USERPROFILE%\.dotnet\tools\roslynator.exe` fallback in script. |
| CLI 1.0.1 / analyzers 5.0.1 pairing unverified | Med | T1 NuGet + actual analyze verification; pin nearest compatible version if needed; record deviation. |
| `.roslynatorconfig` mistaken for build config | Med | Use `.editorconfig` only; document extension-only limitation. |
| `dotnet format` root command applies style/analyzer fixes | High | `--verify-no-changes` + `--severity warn` + explicit include/exclude; never repo-wide fix; no `--include-generated`. |
| Vendor source corrupted by fix sweep | High | Never edit `XtermEngine/`; explicit `--exclude`; git diff proof in report. |
| Large triage backlog (0.1.12: 243 errors) | Med | Scope Core/Ssh/Desktop first, tests deferred with reason; one commit per task. |
| Pre-existing uncommitted user changes in working tree | Med | Commit only task-owned files; leave spec/0.1.22/Benchmarks modifications untouched. |

## Open questions (recommended actions applied)

- Tests in analyzer scope? → Keep `none` until Core/Ssh/Desktop clean; re-evaluate and record reason (no blocking).
- `dotnet format` hard gate timing? → Adopt only after T5 zero-triage state; T6 gate is diagnostics-only until then.
- Deferred rule severity? → `none` + inline justification + gap-register row.

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.
