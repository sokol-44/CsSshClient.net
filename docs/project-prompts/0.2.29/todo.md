# 0.2.29 TODO - CommandLineParser refactor (CS-01)

Source: `docs/projects/20261226-1622-refactoring-clean-code/` slice CS-01.
Scope rule: this source work item/slice is the only scope of this version (no unrelated fixes/features).

## T1 - Baseline / safety net

- [x] Confirm clean baseline (`dotnet build CsSshClient.slnx -c Debug`, `dotnet test CsSshClient.slnx -c Debug --no-build`).
- [x] Capture before `lizard` metrics for `CommandLineParser.cs`.
- [x] Add/adjust characterization tests for touched parsing paths (only if gaps exist). (No gaps found for this structural extraction; existing Core parser tests cover the touched paths.)

**Baseline evidence (2026-12-26):**
- Build: PASS (0 warnings, 0 errors)
- Tests: PASS (Core 198, Desktop 155, Ssh 153 passed / 4 skipped Unix-only; 0 failed)
- Before lizard (`-C 15 -L 80 -w`): `TryParse` 359 NLOC / CCN 108 / 3 params; `ApplyOption` 187 NLOC / CCN 60 / 27 ref params.

## T2 - Refactor TryParse

- [x] Extract small helpers from `TryParse` (behavior-preserving, tests green). Introduced private `ParseState` with `ParseArgs`/`TrySetPositionalHost`/`TryHandleSwitch`/`TryHandleValueSwitch`/`TryHandleLongOption`/`TryBuild`; `TryParse` now orchestrates help-check + parse + build.
- [x] Verify after T2 (`build` + targeted Core tests at minimum). Full solution build+tests green.

## T3 - Refactor ApplyOption

- [x] Extract/organize `ApplyOption` handling (behavior-preserving, tests green). Moved to `ParseState.ApplyOption(pair, out error)` (removed 27 ref params); preserved all key handling/validation/error messages.
- [x] Verify after T3 (`build` + targeted Core tests at minimum). Full solution build+tests green.

**After lizard (`-C 15 -L 80 -w`):** `TryHandleSwitch` 43 NLOC / CCN 20; `TryHandleValueSwitch` 75 NLOC / CCN 21; `TryHandleLongOption` 81 NLOC / CCN 15; `ApplyOption` 178 NLOC / CCN 60 (signature simplified, now 2 params); `TryBuild` 67 NLOC / CCN 21. `TryParse` no longer appears as hotspot.

## T4 - Final verification / evidence

- [x] Capture after `lizard` metrics and record delta.
- [x] Run full verification (`build`, `test`, `format --verify-no-changes`, `dev.ps1 check` or equivalent). `dev.ps1 check` PASS (lint/build/format/analyze/test all exit 0; verdict PASS).
- [x] Update version docs with evidence/outcome/deferred notes.
- [x] Bump version/changelog/docs for 0.2.29 (`Directory.Build.props`, `docs/changelog.md`, `AGENTS.md`).
- [ ] Create tag `v0.2.29` on last verified task commit (when version work is completed). 
