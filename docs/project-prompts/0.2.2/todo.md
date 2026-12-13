# 0.2.2 TODO - deferred follow-ups / visual confirmation

Version: CsSshClient.net 0.2.2.
Source: deferred unfinished items from `../0.2.1/todo.md`.
Work item: `../../../../docs/work-items/20260610-2041-visual-reflow-erase/`.

## A. Manual visual confirmation (user-driven)
- [x] Recheck #1: `mc` starts at real viewport size (no 80x24 first-frame/PTY-size symptom). Confirmed 2026-12-13.
- [x] Recheck #2: width-decrease reflow/remnants from work-item evidence. Confirmed 2026-12-13.
- [x] Recheck #3: Up/Down history and backspace edit erase stale tails. Confirmed 2026-12-13.
- [x] Recheck print256colours baseline. Confirmed 2026-12-13.
- [x] Save "after" captures (do not overwrite originals) and record result in `docs/work-items/20260610-2041-visual-reflow-erase/README.md` / `todo.md`. Evidence: `docs/work-items/20260610-2041-visual-reflow-erase/evidence/visual-retest-test-0.2.1/`.

## B. SshNetSession test seam + race tests
- [x] Test seam: existing internal hooks (`ResolveStartViewportForTest` / `ConsumeReplayForTest` / `WaitForInitialViewportForTestAsync` / viewport accessors) used for no-socket race tests (no risky SshClient/ShellStream abstraction needed).
- [x] Test: resize before shell creation => PTY uses real size; no duplicate window-change. (`SshNetSessionViewportTests`)
- [x] Test: fast auth / late arrange captured by bounded pre-PTY wait (FakeTimeProvider). (`SshNetSessionViewportTests`)
- [x] Test: no resize arrives => timeout fallback uses requested 80x24; later resize sends one window-change. (`SshNetSessionViewportTests`)
- [x] Test: duplicate same-size resize ignored. (`SshNetSessionViewportTests`)
- [x] Test: Desktop reconnect uses fresh bundle/signal and real size. (`InitialPtySizeTests.Reconnect_UsesFreshBundleAndRealViewportSize`)

## C. Package / dependency follow-ups
- [ ] (blocked, external) Bump `XtermSharp.Net.Avalonia` to `[0.2.3]` after NuGet publish (ReflowWider wrapped-line hardening; 0.2.3 tagged in XtermSharp.Net repo).
- [x] Align `tests/CsSshClient.Ssh.Tests/CsSshClient.Ssh.Tests.csproj` `Microsoft.NET.Test.Sdk` to 18.13.0 (others already 18.13.0).
- [x] Avalonia 12.2.1 group bump applied (Desktop + Desktop.Tests) after compatibility check: `dotnet build CsSshClient.slnx -c Debug` clean, Desktop.Tests 135 passed, Ssh.Tests 148 passed.
- [ ] Constraint: do not bump `Microsoft.Extensions.Logging.Abstractions` (SSH.NET dep line), `xunit.v3.mtp-off` major, or BenchmarkDotNet preview.

## D. Conditional
- [ ] If #3 reproduces with real PSReadLine/readline bytes, capture bytes and add a focused XtermSharp.Net test; then pick up package.

## E. Release hygiene
- [x] Update work-item README/todo status after visual confirmation.
- [x] Run `dotnet build CsSshClient.slnx -c Debug` (0 warnings/errors) and relevant tests: `SshNetSessionViewportTests` (4 passed), `InitialPtySizeTests` (3 passed), Desktop.Tests 135 passed, Ssh.Tests 148 passed.
- [x] Update changelog/version when 0.2.2 scope is shipped (0.2.2).
