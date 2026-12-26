# 0.2.29 - Plan - CommandLineParser refactor (CS-01)

## Source / scope

- **Source work item:** `docs/projects/20261226-1622-refactoring-clean-code/` (workspace planning item), slice **CS-01**.
- **Evidence:** `docs/projects/20261226-1622-refactoring-clean-code/research/audit-csSshClient-net.md`, `research/slice-plan.md`.
- **Scope rule:** This source work item/slice is the only scope of this version (no unrelated fixes/features).

## Overview

Behavior-preserving refactor of `CommandLineParser` (`TryParse` CCN 108, `ApplyOption` CCN 60) to reduce complexity and improve readability/maintainability. No CLI behavior changes.

## Phases

### Phase 1 - Baseline / safety net
- Confirm clean baseline in `CsSshClient.net`: build + tests.
- Capture before metrics for `CommandLineParser.cs` (`lizard`).
- Review existing parser tests; add characterization tests only for gaps around touched paths.

### Phase 2 - Refactor `TryParse`
- Extract small named parsing helpers (argument/token handling, option/value consumption, positional/target handling) without changing semantics.
- Keep tests green after each small step.

### Phase 3 - Refactor `ApplyOption`
- Extract per-option/grouped handlers or dispatch helpers.
- Preserve validation, aliases, defaults, and error messages/behavior.

### Phase 4 - Guardrails / evidence
- Capture after metrics (`lizard`) and record delta.
- Run full required verification.
- Update docs with results and deferred follow-ups (if any).

## Verification

Run from `CsSshClient.net/`:

- `dotnet build CsSshClient.slnx -c Debug`
- `dotnet test CsSshClient.slnx -c Debug --no-build`
- `dotnet format CsSshClient.slnx --verify-no-changes`
- `pwsh -NoProfile -File tools/dev.ps1 check` (or record equivalent gate commands)
- `lizard src/CsSshClient.Core/CommandLine/CommandLineParser.cs -l csharp -C 15 -L 80 -w`

## Risks

- **CLI behavior drift:** mitigated by existing Core tests + targeted characterization tests.
- **Error-message/edge-case regressions:** preserve current validation paths; avoid semantic cleanup.
- **Over-refactor:** stop at CS-01 scope (CommandLineParser only).

## Outcome

- Completed (2026-12-26, CS-01 only).
- `CommandLineParser.TryParse` decomposed into `IsHelpRequested` + `ParseState` orchestration (`ParseArgs`/`TrySetPositionalHost`/`TryHandleSwitch`/`TryHandleValueSwitch`/`TryHandleLongOption`/`TryBuild`).
- `ApplyOption` moved to `ParseState.ApplyOption(pair, out error)` removing 27 ref params (behavior/messages preserved).
- Verification: `dotnet build CsSshClient.slnx -c Debug` PASS; `dotnet test CsSshClient.slnx -c Debug --no-build` PASS (506 passed, 4 skipped Unix-only, 0 failed); `dotnet format --verify-no-changes` PASS; `pwsh -NoProfile -File tools/dev.ps1 check` PASS.
- Lizard delta (`-C 15 -L 80`): before `TryParse` CCN 108 / 359 NLOC and `ApplyOption` CCN 60 / 187 NLOC; after `TryParse` no longer hotspot, remaining warnings `TryHandleSwitch` CCN 20, `TryHandleValueSwitch` CCN 21, `TryHandleLongOption` CCN 15, `ApplyOption` CCN 60 / 178 NLOC (2 params), `TryBuild` CCN 21.
- Deferred (out of scope): further `ApplyOption` key-group decomposition; CS-02/CS-03 slices.
