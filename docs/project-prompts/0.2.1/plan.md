# 0.2.1 Plan - fix initial PTY size + visual regressions pickup

Version: CsSshClient.net 0.2.1 (separate from XtermSharp.Net 0.2.2).
Work item: `../../../../docs/work-items/20260610-2041-visual-reflow-erase/`.
Research: `research-question-initial-pty-resize-race.md` + `research-question-initial-pty-resize-race-answer.md`.

## Goal

- Pick up XtermSharp.Net.Avalonia 0.2.2 (engine reflow/erase + Avalonia arrange fix).
- Fix #1: initial SSH PTY/grid size must use the real `TerminalControl`/bridge grid size (not
  default 80x24) on connect/attach/re-attach/reconnect.
- Confirm #2/#3 visually in CsSshClient after dependency update.

## Evidence / status

- #1: `lorem_ipsum_test/*-1-mc.png` (`mc` starts 80x24 in larger viewport).
- #2/#3: fixed/covered in XtermSharp.Net 0.2.2; desktop confirmation pending.
- XtermSharp.Net 0.2.2: published on NuGet; control reports real arranged size, ignores degenerate
  0x0 arrange, invalidates on attach/font-metric change, resets on attach/detach.

## Root cause (#1)

1. `SessionFactory.Create()` builds `TerminalBridge` with default 80x24 and attaches
   `SshTerminalTransportAdapter(session)` before any control exists.
2. `MainWindowViewModel.SwapToTerminal()` creates `TerminalViewModel`, whose ctor starts
   `_ = ConnectAsync();`.
3. `TerminalViewModel.ConnectAsync()` calls
   `session.ConnectAsync(_profile, (uint)_bundle.Bridge.Terminal.Cols, (uint)_bundle.Bridge.Terminal.Rows)`
   - at this point cols/rows are usually still 80x24.
4. `TerminalView` creates `TerminalControl(vm.Bridge)` only after DataContext/view attach; control
   arranges later and `TerminalBridge.NotifyViewportResized()` forwards real size to transport.
5. `SshNetSession.ResizeTerminal()` drops window-change when `_shellStream` is null, so an early
   arrange-before-PTY-ready resize can be lost. A resize after PTY creation is SIGWINCH, but the
   initial PTY size was already wrong for apps that capture startup size (mc).

## Design (per research answer, minimal/risk-aware)

### A. SshNetSession: latch + late-pull + bounded pre-pty wait + dedup replay
- Add `TimeProvider` (default `TimeProvider.System`) and short `initialViewportWait` (default 50ms).
- Add thread-safe latest viewport (`cols/rows/widthPx/heightPx`) + `_viewportReadyTcs`.
- `ResizeTerminal`: ignore 0x0; store latest viewport; complete TCS; if shell exists and grid differs
  from applied size, send `ChangeWindowSize` (outside lock; swallow ObjectDisposed/SshException).
- `ConnectAsync`: do SSH connect/auth/forwarding first (`ConfigureAwait(false)` already used on awaits).
  If no viewport yet, wait bounded time on TCS via `TimeProvider`-backed CTS. Late-pull latest viewport
  right before `CreateShellStream` (fallback to requested initial cols/rows). Pass px to `CreateShellStream`
  when known. After stream creation publish stream and replay only if latest differs from applied.
- Do not send duplicate window-change when pty already created at same size.

### B. SshTerminalTransportAdapter: remember last viewport + optional callback
- Keep forwarding to `ISshSession.ResizeTerminal`.
- Store last valid viewport for diagnostics/reconnect reuse.
- Optional resize callback (for VM readiness signal / tests) invoked with valid sizes.
- No RebindSession unless reconnect path actually needs it (current reconnect creates a fresh bundle).

### C. SessionFactory / SessionBundle / TerminalViewModel
- `SessionBundle` carries `Task InitialViewportReady` (default completed).
- `SessionFactory` wires adapter callback to a TCS completed on first valid resize.
- `TerminalViewModel.ConnectAsync()` awaits `InitialViewportReady` with bounded timeout (cap 300-500ms;
  0ms/skip when already completed) before reading `Bridge.Terminal.Cols/Rows` and calling
  `session.ConnectAsync(...)`. Fallback to current bridge size (keeps real 80x24 and headless tests safe).
- Reconnect creates fresh bundle/signal (existing behavior).

### D. Keep no-resize-storm invariant
- `TerminalBridge.NotifyViewportResized` already ignores same-size/out-of-range.
- SshNetSession dedupes by applied grid size.
- No extra manual resize after connect when unchanged.

## Files to change

- `src/CsSshClient.Ssh/SshNetSession.cs` - viewport latch/wait/replay.
- `src/CsSshClient.Desktop/Services/SshTerminalTransportAdapter.cs` - resize callback/cache.
- `src/CsSshClient.Desktop/Services/SessionFactory.cs` - bundle signal wiring.
- `src/CsSshClient.Desktop/ViewModels/TerminalViewModel.cs` - wait for viewport, then connect.
- `tests/CsSshClient.Ssh.Tests/*` - SshNetSession race tests (FakeTimeProvider, test seam).
- `tests/CsSshClient.Desktop.Tests/Fakes.cs` - record initial connect cols/rows; controllable viewport signal.
- `tests/CsSshClient.Desktop.Tests/*` - VM/factory integration tests.

## Test plan

- SshNetSession: resize before shell created => initial pty uses real size, no duplicate window-change.
- SshNetSession: auth completes before arrange => bounded wait captures late arrange (FakeTimeProvider).
- SshNetSession: no resize arrives => timeout fallback uses requested 80x24; later resize sends one window-change.
- SshNetSession: duplicate same-size resize => no duplicate window-change.
- Desktop VM: real viewport-ready before connect => ConnectAsync receives real cols/rows.
- Desktop VM: no viewport signal => fallback connect (no hang).
- Desktop VM: reconnect uses fresh bundle/signal and real size.
- Manual: `--no-tabs` connect, tab connect, disconnect/reconnect, mc startup size, visual-errors captures.

## Risks

- Real 80x24 viewport: bridge suppresses same-size resize; timeout fallback is correct but costs bounded wait.
  Keep wait short (50ms in SshNetSession pre-pty; VM-side cap small).
- SshNetSession tests need seam (protected virtual CreateShellStreamCore or internal factory) to avoid real sockets.
- Keep `ConnectAsync` off UI thread / no UI starvation (`ConfigureAwait(false)`; no sync-over-async).
- XtermSharp 0.2.2 fixes are in package; desktop still needs visual confirmation.
- Do not encode PuTTY Arabic shaping/BiDi / Thai combining as expected.

## Safe package bumps (evaluated)

- Apply now: `XtermSharp.Net.Avalonia` 0.2.0 -> 0.2.2.
- Add for tests: `Microsoft.Extensions.TimeProvider.Testing` (11.0.1) in Ssh.Tests.
- Safe candidates: `Microsoft.Extensions.DependencyInjection` 11.0.1, `Microsoft.NET.Test.Sdk` 18.13.0,
  `xunit.runner.visualstudio` 4.0.2.
- Group candidate after build/test: Avalonia 12.2.1 (all Avalonia packages together).
- Defer: `Microsoft.Extensions.Logging.Abstractions` (SSH.NET dep line), `xunit.v3.mtp-off` major,
  BenchmarkDotNet preview.
