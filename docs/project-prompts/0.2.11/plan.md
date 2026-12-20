# 0.2.11 Plan - Static analysis and code-quality gates (CsSshClient.net)

## Source

- Workspace project: `docs/projects/20261213-1208-static-analysis-and-code-quality-automation/`
- Decisions: `implementation-choices.md` (D1-D23 selected, 2026-12-20)
- Rule matrix: `rule-adoption-matrix.md`
- This repo spec: `docs/project-prompts/0.2.11-static-analysis-quality-gates.md`

## Scope (explicit)

This version covers only static-analysis/code-quality automation for **CsSshClient.net**. The source project item above is the only scope of this version. No unrelated fixes/features. No XtermSharp.Net changes.

## Current baseline

- .NET 10 / Avalonia 12 app (`CsSshClient.sln`), `TreatWarningsAsErrors` in build props, Roslynator.Analyzers 5.0.1 only.
- `tools/dev.ps1` exists (format/lint/audit/analyze/test etc.) but analyze/format scripts contain stale XtermEngine refs and hardcoded analyze debt text.
- `.editorconfig` has Roslynator rules and generated-code handling; no BannedSymbols.txt, no Threading/Meziantou/BannedApi packages, no tool manifest.

## Decisions applied

- D1-A phased rollout; D2-A keep direct PackageReference model.
- D3-A upgrade/align Roslynator (5.1.0 / CLI 1.0.2) with smoke checks.
- D4-A explicit NetAnalyzers Recommended + EnforceCodeStyleInBuild; D5-A NuGetAudit all/moderate.
- D6-A BannedSymbols: `Environment.GetEnvironmentVariables()` + `Renci.SshNet.Logging.SshNetLoggingConfiguration.WiresharkKeyLogFilePath`.
- D7-A Threading.Analyzers P0 warnings, VSTHRD111 scoped. D8-A Meziantou phased/tuned.
- D9-A doc comments silent in CsSshClient.net. D10-B RCS1043 none (Avalonia App partial), RCS1161/RCS1194 deferred.
- D11-A tests/tools selective (keep P0 safety). D12-A generated_code exclusions.
- D13-A Roslynator gate parses warning/error diagnostics (not exit-code-only). D20-A remove stale XtermEngine refs.
- D15-A/D16-A optional gitleaks/OSV-Scanner wrappers (skip when missing). D17-A minimal ArchUnitNET boundaries.
- D18-A debt register in `docs/todo/todo-static-analysis.md`. D19-A local dotnet tool manifest.
- D21-A add `check` meta-command; D23-A run-scoped reports + VERDICT/EXIT/ARTIFACT.

## Phases / tasks

### T1 - Version prompt + baseline capture
- Create version prompt/spec/plan/todo.

### T2 - Tool manifest + dev.ps1 gate alignment
- Add `.config/dotnet-tools.json` pinning `roslynator.dotnet.cli` 1.0.2.
- Align `tools/dev.ps1`/dev-lib scripts to D23 report contract and D13 analyze parsing.
- Remove stale `XtermEngine/` references and hardcoded fixed/deferred counts (D20-A).
- Add/confirm `check` meta-command (D21-A).

### T3 - Analyzer package/config baseline (Phase 1)
- Add Roslynator.Analyzers 5.1.0 and Microsoft.CodeAnalysis.BannedApiAnalyzers 5.6.0 (Directory.Build.props, PrivateAssets=all).
- Set explicit analysis/NuGetAudit props.
- Add `BannedSymbols.txt` (D6-A).
- Update `.editorconfig` (generated_code, tests/tools selective policy, deferred Roslynator rules).

### T4 - Threading + Meziantou analyzers (Phase 2/3)
- Add Threading.Analyzers + Meziantou.Analyzer.
- Configure VSTHRD002/100/110 warnings; scope VSTHRD111.
- Tune MA/CA overlaps and fix in-scope diagnostics.

### T5 - Debt register + ArchUnitNET smoke
- Add `docs/todo/todo-static-analysis.md`.
- Add minimal ArchUnitNET boundary tests or record explicit deferral.

### T6 - Verification and closeout
- Run full local gates. Fix errors until clean.
- Record outcomes.
- Commit per Tx; tag final commit as `v0.2.11`.

## Verification

```powershell
dotnet tool restore
pwsh -File tools/dev.ps1 build -Config Debug
pwsh -File tools/dev.ps1 test -Config Debug
pwsh -File tools/dev.ps1 format -Severity warn
pwsh -File tools/dev.ps1 analyze -AnalyzeMode Gate
pwsh -File tools/dev.ps1 lint -List
pwsh -File tools/dev.ps1 audit -List
pwsh -File tools/dev.ps1 check
```