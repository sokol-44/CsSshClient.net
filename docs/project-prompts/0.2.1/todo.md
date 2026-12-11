# 0.2.1 TODO - fix initial PTY size + visual regressions pickup

Version: CsSshClient.net 0.2.1 (NOT XtermSharp.Net 0.2.2).
Work item: `../../../../docs/work-items/20260610-2041-visual-reflow-erase/`.
Research answer: `research-question-initial-pty-resize-race-answer.md` (use as design input).

## Package / deps
- [x] Confirm `XtermSharp.Net.Avalonia` 0.2.2 is published on NuGet.
- [x] Bump `src/CsSshClient.Desktop/CsSshClient.Desktop.csproj` to `XtermSharp.Net.Avalonia` `[0.2.2]`.
- [x] Add `Microsoft.Extensions.TimeProvider.Testing` 11.0.1 to `tests/CsSshClient.Ssh.Tests`.
- [ ] Consider safe bumps after build/test: `Microsoft.Extensions.DependencyInjection` 11.0.1, `Microsoft.NET.Test.Sdk` 18.13.0, `xunit.runner.visualstudio` 4.0.2.
- [ ] Consider Avalonia 12.2.1 group bump only after compatibility check/build.
- [ ] Do not bump: `Microsoft.Extensions.Logging.Abstractions` (SSH.NET dep line), `xunit.v3.mtp-off` major, BenchmarkDotNet preview.

## #1 Initial PTY size (code)
- [x] `SshNetSession`: store latest viewport + ready TCS; bounded pre-pty wait (TimeProvider); late-pull viewport before CreateShellStream; pass px; replay pending resize only when grid differs.
- [ ] `SshNetSession`: add test seam (protected virtual CreateShellStreamCore / internal hook) for no-socket tests.
- [x] `SshTerminalTransportAdapter`: optional resize callback for readiness signal (viewport-ready).
- [x] `SessionFactory`/`SessionBundle`: wire initial-viewport-ready task (default completed for tests).
- [x] `TerminalViewModel.ConnectAsync()`: await viewport-ready with short timeout, then pass real bridge cols/rows to `ConnectAsync`.
- [x] Reconnect uses fresh bundle/signal (factory creates new bundle/TCS) - covered by existing reconnect path; manual reattach visual confirmation still pending.
- [x] Preserve no same-size resize storm / no duplicate window-change (bridge same-size guard + SshNetSession applied-size dedupe).

## #1 Tests
- [ ] SshNetSession: resize before shell creation => pty uses real size, no duplicate window-change.
- [ ] SshNetSession: fast-auth/late-arrange captured by bounded wait (FakeTimeProvider).
- [ ] SshNetSession: timeout fallback to 80x24, then later resize sends one window-change.
- [ ] SshNetSession: duplicate same-size resize ignored.
- [x] Desktop VM/factory: real viewport-ready before connect => real initial cols/rows (`InitialPtySizeTests`).
- [x] Desktop VM: no viewport signal => fallback connect (no hang) (`InitialPtySizeTests`).
- [ ] Desktop VM: reconnect uses fresh bundle/signal.
- [x] Run targeted tests: Desktop.Tests 132 passed; Ssh.Tests 144 passed. Full sln not run (Benchmarks has stale missing CsSshClient.Terminal ref).

## Visual confirmation
- [ ] Manual recheck #1 (`mc` starts at real viewport size, no 80x24 first frame behavior).
- [ ] Manual recheck #2 width-decrease reflow/remnants from work-item evidence.
- [ ] Manual recheck #3 Up/Down/backspace stale-tail erasure.
- [ ] Manual recheck print256colours baseline.
- [ ] Save "after" captures (do not overwrite originals) and record result in work item.

## Deferred / follow-up
- [ ] 0.1.14 visual golden harness (separate scope; uses work-item evidence).
- [ ] If #3 reproduces with real PSReadLine/readline bytes, capture bytes and add focused XtermSharp.Net test.
