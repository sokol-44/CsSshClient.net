# 0.2.7 Answers - Linux test parity, cross-platform reliability & 0.2.6 Linux validation

Resolved from work-item research (2026-12-13/14). Source of truth for full detail: `../../../../docs/work-items/20261213-1206-linux-test-parity-and-cross-platform-reliability/research/`.

## qA. Glyph buffer drift / terminal text correctness - RESOLVED (research)

Source: `research/qA-answer.md`.

- Likely root cause for `... PREEMPn`: buffer/column divergence, not Skia AA. Debian fallback font (DejaVu Sans Mono/Liberation Mono via Fontconfig) gives wider advance than Windows font -> fewer `Cols` for same pixel width; if right margin/resize clamp or mid-feed arrange race happens, trailing banner chars overwrite last column, leaving `... PREEMPn`.
- Contributing races: `ArrangeOverride` (`80x24` -> narrower cols) racing feed; `TerminalBridge` slice parse-budget drain before assertion; host-dependent MOTD/banner + PTY/locale/line-ending variance.
- Deterministic test design (agreed direction): bundle SIL OFL monospace `.ttf` as `avares://` in test project; replace host banner with seeded UTF-8 fixture fed synchronously; assert terminal buffer/cells first (`Cols/Rows/Cursor/cell code+width+attr`) before Skia capture; then structural ink-pixel threshold (not exact PNG hash). Capture frames via bounded `Dispatcher.UIThread.RunJobs()` + `AvaloniaHeadlessPlatform.ForceRenderTimerTick()` pump.
- Diagnostics on mismatch: emit row/hex/codepoint/width/cursor dump (`TerminalBufferDiagnostics`-style) into assertion failure; include input hex.
- Isolation: separate engine buffer assertions (Core/XtermSharp) from headless Skia render assertions (Desktop.Tests). Use `tools/XtermEscapeSequenceRunner -Strict` for parser/reflow isolation.
- Golden/snapshot policy: avoid raw cross-OS PNG hash; prefer buffer invariants + glyph-id checks (`SKFont.GetGlyph`) + luminance/ink thresholds; if snapshots needed, per-OS baselines (`Verify.ImageSharp`) only for small targeted fixtures.

## qB. SSH.NET cancellation / timeout semantics - RESOLVED (research)

Source: `research/qB-answer.md`.

- SSH.NET 2026.0.1 semantics: `ConnectAsync(ct)` observes token/timeout for TCP connect; DNS/banner/KEX/host-key/auth/channel-open waits inside `WaitOnHandle` are bounded by `ConnectionInfo.Timeout`, not caller token. `CreateShellStream` has no async overload/token. `ShellStream.ReadAsync` observes token; `WriteAsync` can block on channel-window wait bounded by timeout.
- Recommended pattern: pre-flight cancellable DNS (`Dns.GetHostAddressesAsync`) before connect; always set finite `ConnectionInfo.Timeout` (clamped, never infinite); unblock caller via `WaitAsync(ct)` / bounded wait; single-owner disposal of `SshClient` in background connect task (`Interlocked` ownership guard) - never dispose concurrently from cancel callback. Optional socket-level abort boundary (`DiagnosticTcpBridge`) for deterministic <5ms KEX abort in tests/diagnostic mode.
- Teardown: cancel read CTS first, await read loop bounded, dispose `ShellStream` bounded (guard #1851), call `client.Dispose()` once (no redundant `Disconnect()`).
- Non-flaky cancel-mid-handshake test: in-process `LoopbackSshTarpitServer` (`TcpListener` port 0) that accepts TCP, reads client banner, sends server banner, signals `TaskCompletionSource` "KEX reached", then stalls; cancel after barrier; assert caller unblocks quickly and no unobserved task exceptions.
- Version note: 2026.0.1 latest stable at research time; 2026.0.2 prereleases track `#1851` ShellStream.Dispose deadlock fix but do not add KEX cancellation token support. Recheck before upgrade.

## qC. Cross-platform agent/socket behavior - RESOLVED (research)

Source: `research/qC-answer.md`.

- Split tests into two layers: protocol framing over in-memory/stream transport (cross-platform) vs OS transport semantics (platform-specific).
- Windows: named pipe `\\.\pipe\openssh-ssh-agent`, `ERROR_PIPE_BUSY` / missing-pipe polling semantics; use unique test pipe names; `NamedPipeClientStream.ConnectAsync(timeout,ct)`.
- Unix: `AF_UNIX` `UnixDomainSocketEndPoint` to `SSH_AUTH_SOCK` path; do not use `NamedPipeClientStream` for Unix agent (CoreFxPipe_ prefix incompatibility). Missing/stale socket fails fast (`ENOENT`/`ECONNREFUSED`), not busy-poll. Keep socket paths short (<104 bytes for macOS/BSD, <108 Linux); use `/tmp/cssh-*` in tests.
- Preconditions: dynamic skip with explicit reason. Windows pipe tests only on Windows. Unix socket tests only where `AF_UNIX` supported. Live system-agent probe skips when `SSH_AUTH_SOCK` missing/unset (expected on headless rig non-forwarded session) or Windows agent pipe absent. GUI-confirm (`ssh-add -c` / askpass) tests require interactive desktop/askpass env; skip otherwise.
- Meaningful Unix parity cases: missing socket fast fail, stale socket fast fail, accept-starved/stalled sign timeout + fallback, restrictive permissions (`0000`) where not root.

## qD. Linux/macOS runtime reliability - RESOLVED (research)

Source: `research/qD-answer.md`.

- Linux runtime risks: Fontconfig/fallback metric drift; missing `libfontconfig1`/Skia native deps (`DllNotFoundException` for libSkiaSharp); X11/Wayland/Framebuffer/OpenGL availability; DBus clipboard/portal hangs on headless sessions; $TERM/$LANG/PTY differences.
- Mitigations: bundle deterministic test font (`avares://`) in tests; configure `X11PlatformOptions` rendering fallback (Glx/Egl/Software) where appropriate; guard clipboard/portal calls with timeout; collect env diagnostics (locale, fonts, dotnet, kernel, tty/PTY, DISPLAY/WAYLAND/WSL/DBUS).
- Packaging/runtime matrix (research recommendation): build required for win-x64/linux-x64/linux-arm64/osx-x64/osx-arm64; automated full gate win-x64 + linux-x64 (rig); linux-arm64/osx compile-verified unless runner available. Smoke: publish + `--version/--help` + native lib checks (`ldd`/`otool`/layout) + crash-dump readiness.
- Smoke tests on Linux rig/WSL: opt-in via `tools/dev.ps1` (smoke-linux/linux-parity), not PR-blocking CI gate by default. WSL2 distinguished from WSL1 for `createdump`/ptrace.

## qE. Test strategy - RESOLVED (research)

Source: `research/qE-answer.md`.

- Three-tier model: Tier 1 hard gates (fast deterministic Core/Ssh/Desktop headless + `XtermEscapeSequenceRunner -Strict`); Tier 2 opt-in/manual/rig-only/live/packaging/heavy-dump/fuzz; Tier 3 platform-skipped with explicit justification.
- Prevent "green because skipped": separate permanent platform-skip from temporary defect-deferral; deferred skips require issue/work-item id + expiry + reason; post-test TRX audit fails on untracked skips / expired deferrals / over-budget deferred skips. Require paired cross-OS coverage when one OS skips a transport semantic.
- Linux parity checklist (by category): Core (path/line-ending normalization, FakeTimeProvider, Unix perms, canaries); Ssh (loopback port 0 + TCS barriers, Windows pipe vs Unix AF_UNIX split, no SSH_AUTH_SOCK assumption, finite ConnectTimeout, serialized DebugLog); Desktop (pin xunit 3.2.2 + Avalonia.Headless.XUnit 12.1.6, bundled font, buffer-before-pixels, frame pump, child-process dump isolation); RigProbe (live sshd scenarios, canary leak check); Fuzz (replay corpus on Linux too).

## Q6. 0.2.6 Linux-untested carry-over - RESOLVED (validated 2026-12-15)

Source: `../0.2.6/answers.md` Q5.

- Validated on Debian rig (`pwshdotnet@192.168.0.12`, CsSshClient.net `master@583140b`): Debug build clean; Core 178/0/0, Ssh 134/0/10, Desktop 130/0/0 passed.
- XDG path resolution + fallback PASS; log/dump dirs created with `0700`.
- SIGUSR1 dump-and-exit smoke PASS (dump written; wired `onExit` exited 0). Diagnostic bundle export PASS (zip with manifest/snapshot/tail/logs/dumps).
- createdump present/readiness safe probe PASS (no `DOTNET_Dbg*` env; no core dump forced).
- `dev.ps1 dump-capture` on Linux: Windows-only by design (expected).
- Finding: dump/log files observed `0664` while dirs `0700`. User decision: `0600` file-mode hardening not needed for now (no fix requested).
- Evidence: `../../../../docs/work-items/20261213-1206-linux-test-parity-and-cross-platform-reliability/evidence/linux-rig-q6-2026-12-15.md`.

## Q7. Glyph drift ownership boundary - RESOLVED (default accepted)

- Confirmed split (default): XtermSharp.Net 0.2.5 owns engine/reflow/render invariants and deterministic engine/control tests; CsSshClient.net 0.2.7 owns Desktop harness/tests (seeded fixture, font bundling in Desktop.Tests if not moved), rig evidence, skip-governance, and integration verification.
- If a fix is required in XtermSharp.Net terminal control/engine (likely per qA), land it in XtermSharp.Net 0.2.5 first and bump/pin CsSshClient.net dependency as needed.

## Session updates (2026-12-16)

- qA (1206/1215): glyph drift reproduced on Linux rig; buffer correct/wrapped at 49 cols (no engine corruption). XtermSharp 0.2.5 fixed test determinism + added hex dump/comparator/invariants. CsSshClient Desktop glyph test unskip/bump still pending.
- qB: added caller-unblock on cancel in `SshNetSession.ConnectAsync` (`WaitAsync(ct)` + single-owner abandon/dispose on cancel) and post-connect cancel guard before shell open. Existing cancel/secret-redaction tests pass. #1851 rechecked (2026.0.1; workaround retained).
- qC: added Unix AF_UNIX agent tests (missing/stale socket, wedged I/O timeout, restrictive perms) with OS/root precondition skips. Agent test suite passes on Windows (24 pass, 4 skip). Linux-rig validation of new cases still pending.
- qD: added `tools/linux-env-diagnostics.sh`, `tools/linux-smoke.sh`, macOS checklist in `tools-to-install.md`. Linux-rig run/evidence pending.
- qE: added `tools/check-skipped-tests.ps1` + `tools/skip-allowlist.json`; codified OS test matrix/skip policy (`docs/development/os-test-matrix.md`). 1206 matrix/skip-policy todo marked done.
