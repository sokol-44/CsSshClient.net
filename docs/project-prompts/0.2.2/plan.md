# 0.2.2 Plan - deferred follow-ups / visual confirmation

Version: CsSshClient.net 0.2.2 (separate from XtermSharp.Net versioning).
Source: unfinished items deferred from `../0.2.1/todo.md` (0.2.1 released as `v0.2.1`).
Work item (visual evidence): `../../../../docs/work-items/20260610-2041-visual-reflow-erase/`.

## Goal

Close the deferred 0.2.1 follow-ups: confirm the #1/#2/#3 visual fixes on a real build, add the missing SshNetSession race tests, and apply the small dependency follow-ups that were intentionally not mixed into 0.2.1.

## Scope

### A. Manual visual confirmation (user-driven) — DONE (2026-12-13)
- [x] Recheck #1: `mc` starts at real viewport size (no 80x24 first-frame/PTY-size symptom).
- [x] Recheck #2: width-decrease reflow/remnants (`print256colours.sh` / mc) no leftover wrapped fragments.
- [x] Recheck #3: Up/Down history and backspace edit erase stale tails (bash/PSReadLine cases as available).
- [x] Recheck print256colours baseline (colors still sane after reflow/erase fixes).
- [x] "After" captures saved: `docs/work-items/20260610-2041-visual-reflow-erase/evidence/visual-retest-test-0.2.1/` (README). Work-item README/todo updated.

### B. SshNetSession test seam + race tests (deferred from 0.2.1) — DONE
- [x] Test seam: existing internal hooks (ResolveStartViewportForTest / ConsumeReplayForTest / WaitForInitialViewportForTestAsync / viewport accessors) used for no-socket race tests.
- [x] Tests (FakeTimeProvider where timing matters) in 	ests/CsSshClient.Ssh.Tests/SshNetSessionViewportTests.cs:
  - resize before shell creation => PTY uses real size; no duplicate window-change.
  - fast auth / late arrange captured by bounded pre-PTY wait.
  - no resize arrives => timeout fallback uses requested 80x24; later resize sends one window-change.
  - duplicate same-size resize ignored.
- [x] Desktop test: reconnect uses fresh bundle/signal and real size (InitialPtySizeTests.Reconnect_UsesFreshBundleAndRealViewportSize).

### C. Package / dependency follow-ups
- [ ] Bump `XtermSharp.Net.Avalonia` to `[0.2.3]` after it is published on NuGet (0.2.3 is tagged in XtermSharp.Net repo; contains ReflowWider wrapped-line hardening). Keep `[0.2.2]` until published.
- [x] Finish safe bump: align `tests/CsSshClient.Ssh.Tests` `Microsoft.NET.Test.Sdk` to 18.13.0 (other test projects already 18.13.0; DI/runner already bumped).
- [x] Avalonia 12.2.1 group bump applied (Desktop + Desktop.Tests) after compatibility check/build; solution build + Desktop.Tests + Ssh.Tests passed.
- [ ] Do not bump (constraint): `Microsoft.Extensions.Logging.Abstractions` (SSH.NET dep line), `xunit.v3.mtp-off` major, BenchmarkDotNet preview.

### D. Conditional follow-up
- If #3 reproduces with real PSReadLine/readline bytes, capture bytes and add a focused XtermSharp.Net test (separate repo) and then pick up the package.

## Out of scope
- 0.1.14 visual golden harness (separate scope; uses work-item evidence) unless explicitly scheduled.
- New XtermSharp.Net public API unless required by a confirmed repro.
- PuTTY parity for known Arabic shaping/BiDi / Thai combining defects.

## Acceptance
- Manual #1/#2/#3 confirmed on a fresh Debug build; "after" evidence recorded in the work item.
- New SshNetSession/Desktop tests pass and cover the deferred race cases.
- `dotnet build CsSshClient.slnx -c Debug` and relevant tests pass.
- Package bumps are consistent across test projects; Avalonia bump only lands with a passing build.

## Files likely touched
- `docs/project-prompts/0.2.1/todo.md` (deferred markers)
- `docs/project-prompts/0.2.2/{plan.md,todo.md}`
- `src/CsSshClient.Ssh/SshNetSession.cs` (test seam only, if needed)
- `tests/CsSshClient.Ssh.Tests/*` (new race tests / seam support)
- `tests/CsSshClient.Desktop.Tests/*` (reconnect signal test)
- `src/CsSshClient.Desktop/CsSshClient.Desktop.csproj` (XtermSharp.Net.Avalonia bump when published)
- `tests/CsSshClient.Ssh.Tests/CsSshClient.Ssh.Tests.csproj` (Test.Sdk align)
- Avalonia package versions (group bump, if taken)
