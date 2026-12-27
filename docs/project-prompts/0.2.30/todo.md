# 0.2.30 TODO - CommandLineParser ApplyOption decomposition (CS-01 follow-up)

Source: `docs/projects/20261226-1622-refactoring-clean-code/` slice CS-01 follow-up.
Scope rule: this source work item/slice is the only scope of this version (no unrelated fixes/features).

## T1 - Baseline / safety net

- [ ] Confirm clean baseline (`dotnet build CsSshClient.slnx -c Debug`, `dotnet test CsSshClient.slnx -c Debug --no-build`).
- [ ] Capture before `lizard` metrics for `CommandLineParser.cs`.
- [ ] Add/adjust characterization tests only if a gap is found.

## T2 - Decompose ApplyOption

- [ ] Extract key-group handlers from `ApplyOption` (behavior-preserving, tests green).
- [ ] Verify after T2 (`build` + targeted Core tests at minimum).

## T3 - Final verification / release

- [ ] Capture after `lizard` metrics and record delta.
- [ ] Run full verification (`build`, `test`, `format --verify-no-changes`, `dev.ps1 check`).
- [ ] Update version docs/changelog/AGENTS/Directory.Build.props for 0.2.30; record evidence.
- [ ] Create tag `v0.2.30` on last verified task commit.