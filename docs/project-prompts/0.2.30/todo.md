# 0.2.30 TODO - CommandLineParser ApplyOption decomposition (CS-01 follow-up)

Source: `docs/projects/20261226-1622-refactoring-clean-code/` slice CS-01 follow-up.
Scope rule: this source work item/slice is the only scope of this version (no unrelated fixes/features).

## T1 - Baseline / safety net

- [x] Confirm clean baseline (`dotnet build CsSshClient.slnx -c Debug`, `dotnet test CsSshClient.slnx -c Debug --no-build`).
- [x] Capture before `lizard` metrics for `CommandLineParser.cs`.
- [x] Add/adjust characterization tests only if a gap is found. (No gaps found; existing parser tests cover option cases.)

## T2 - Decompose ApplyOption

- [x] Extract key-group handlers from `ApplyOption` (behavior-preserving, tests green).
- [x] Verify after T2 (`build` + targeted Core tests at minimum). Full build+tests green.

## T3 - Final verification / release

- [x] Capture after `lizard` metrics and record delta.
- [x] Run full verification (`build`, `test`, `format --verify-no-changes`, `dev.ps1 check`). `dev.ps1 check` PASS (verdict PASS, lint/build/format/analyze/test exit 0).
- [x] Update version docs/changelog/AGENTS/Directory.Build.props for 0.2.30; record evidence.
- [ ] Create tag `v0.2.30` on last verified task commit.