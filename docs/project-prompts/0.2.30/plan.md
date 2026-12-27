# 0.2.30 - Plan - CommandLineParser ApplyOption decomposition (CS-01 follow-up)

## Source / scope

- **Source work item:** `docs/projects/20261226-1622-refactoring-clean-code/` slice CS-01 follow-up.
- **Scope rule:** This source work item/slice is the only scope of this version (no unrelated fixes/features).

## Overview

Behavior-preserving decomposition of `ParseState.ApplyOption` (currently CCN 60) into small key-group handlers. No CLI behavior changes.

## Phases

### Phase 1 - Baseline
- Confirm clean baseline (build+tests).
- Capture before lizard metrics.

### Phase 2 - Decompose ApplyOption
- Extract key-group handlers (identity/algorithms/proxy/timeout-compression/bools/simple values) with identical validation/messages.
- Keep tests green.

### Phase 3 - Final verification / release
- Capture after lizard metrics.
- Run full verification.
- Update version docs/changelog/AGENTS version bump.
- Commit per Tx; tag `v0.2.30` on last verified commit.

## Verification

- `dotnet build CsSshClient.slnx -c Debug`
- `dotnet test CsSshClient.slnx -c Debug --no-build`
- `dotnet format CsSshClient.slnx --verify-no-changes`
- `pwsh -NoProfile -File tools/dev.ps1 check`
- `lizard src/CsSshClient.Core/CommandLine/CommandLineParser.cs -l csharp -C 15 -L 80 -w`

## Outcome

- Completed (2026-12-27, CS-01 follow-up only).
- `ParseState.ApplyOption` decomposed into `TrySplitOption` + `TryApplyOptionValue` dispatch + small handlers; option semantics/validation/messages preserved.
- Verification: build/test/format PASS; `dev.ps1 check` PASS.
- Lizard delta (`-C 15 -L 80`): before `ApplyOption` CCN 60 / 178 NLOC; after `ApplyOption` hotspot removed, remaining `TryApplyOptionValue` CCN 27 (dispatch), `TryHandleSwitch` CCN 20, `TryHandleValueSwitch` CCN 21, `TryHandleLongOption` CCN 15, `TryBuild` CCN 21.
- Deferred (out of scope): CS-02, CS-03.
