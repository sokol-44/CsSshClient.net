# 0.2.11 TODO - Static analysis and code-quality gates (CsSshClient.net)

Source project: `docs/projects/20261213-1208-static-analysis-and-code-quality-automation/`
Scope: CsSshClient.net only. This project item is the only scope of this version (no unrelated fixes/features).

## T1 - Version prompt + baseline capture
- [x] Create `docs/project-prompts/0.2.11-static-analysis-quality-gates.md`.
- [x] Create `docs/project-prompts/0.2.11/plan.md`.
- [x] Create `docs/project-prompts/0.2.11/todo.md`.

## T2 - Tool manifest + dev.ps1 gate alignment
- [x] Add `.config/dotnet-tools.json` (roslynator.dotnet.cli 1.0.2).
- [x] Align `tools/dev.ps1`/dev-lib scripts to D23 report contract (`VERDICT/EXIT/ARTIFACT`) for analyze/format/audit (incremental; existing report dirs preserved).
- [x] `analyze`: parse warning/error diagnostics (not exit-code-only); remove stale hardcoded fixed/deferred counts (D13-A).
- [x] Remove stale XtermEngine refs in analyze/format gate scripts (D20-A) - none found in analyze-cli.ps1/format-check.ps1; stale 0.1.21 refs removed.
- [x] Add `check` meta-command (D21-A).

## T3 - Analyzer package/config baseline (Phase 1)
- [x] Add Roslynator.Analyzers 5.1.0 and Microsoft.CodeAnalysis.BannedApiAnalyzers 5.6.0 in `Directory.Build.props` (`PrivateAssets=all`).
- [x] Set explicit analysis/NuGetAudit props in `Directory.Build.props`.
- [x] Add `BannedSymbols.txt` (D6-A: GetEnvironmentVariables + SSH.NET WiresharkKeyLogFilePath).
- [x] Update `.editorconfig` (generated_code, tests/tools selective policy, deferred Roslynator rules, phased NetAnalyzers baseline).

## T4 - Threading + Meziantou analyzers (Phase 2/3)
- [x] Add Microsoft.VisualStudio.Threading.Analyzers 18.13.4.
- [x] Add Meziantou.Analyzer 3.0.359.
- [x] Configure VSTHRD100/110 warnings; VSTHRD002/111/others suggestion (SSH sync callback sites deferred, tracked).
- [x] Tune MA/CA overlaps (phased suppressions) and fix in-scope diagnostics.

## T5 - Debt register + ArchUnitNET smoke
- [x] Add `docs/todo/todo-static-analysis.md` debt register.
- [x] ArchUnitNET minimal boundary tests deferred explicitly (recorded in debt register; package/test wiring left for follow-up).

## T6 - Verification and closeout
- [x] Run all relevant gates/tests; fix errors in loop until clean. (check 20261220-220843: lint=0 build=0 format=0 analyze=0 test=0 PASS)
- [x] Record verification outcomes (see commit evidence; fixed pre-existing lint findings blocking gate; fixed check.ps1 test invocation; updated AboutViewModelTests version to v0.2.11).
- [x] Commit per Tx; tag final commit as `v0.2.11` (lightweight).