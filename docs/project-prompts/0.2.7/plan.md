# 0.2.7 Plan - Linux test parity, cross-platform reliability & 0.2.6 Linux validation

Version: CsSshClient.net 0.2.7 (cross-platform reliability/test-parity hardening; no SSH protocol feature expansion).
Current shipped version at plan time: 0.2.6 (`v0.2.6`, diagnostics/crash-dump hardening).
Source work items / inputs:
- `../../../../docs/work-items/20261213-1206-linux-test-parity-and-cross-platform-reliability/` (main; qA-qE research answered)
- `../0.2.6/` (Linux code paths supported but untested; Q5 carry-over)
- XtermSharp.Net companion plan: `../../../../XtermSharp.Net/docs/project-prompts/0.2.5/plan.md` (glyph/reflow/render-side fix if needed)
- Glyph diagnostic/comparison harness: `../../../../docs/work-items/20261213-1215-glyph-rendering-comparison-harness/` (owns glyph drift qA + diagnostic/comparison tooling; 1206 owns non-glyph Linux-parity acceptance)

## Scope (only scope of this version)
- Work item 1206 only (Linux test parity + cross-platform reliability + 0.2.6 Linux validation carry-over).
- No unrelated product features, UI work, or protocol expansion outside 1206.

## Goal

Make the Linux/Windows test and runtime story deterministic and evidence-backed: close the deferred Linux glyph drift, harden SSH.NET cancel/agent-socket test behavior, validate 0.2.6 Linux diagnostics paths on the Debian rig, and codify skip/test-gate governance so skips cannot hide regressions.

## Confirmed inputs / constraints

- qA-qE research answers exist (work item 20261213-1206); use them as design input, not as unverified fact.
- 0.2.6 Linux was code-supported but untested (XDG paths, SIGUSR1, `0600/0700`, createdump env readiness text only) - 0.2.7 validates on rig.
- Linux rig: `pwshdotnet@192.168.0.12` (Debian, pwsh 7.7.0, .NET 10.0.404).
- Guardrails: no SSH.NET fork/private reflection; no secrets/canaries/payloads in logs/docs; `DebugLog.Level` Off by default; static-sink tests serialized; keep `just`/`tools/dev.ps1` command surface.
- Build on existing services/tests; do not redesign diagnostics/SSH architecture.

## Scope

### A. 0.2.6 Linux validation carry-over (must-do evidence)

- [ ] Validate on Debian rig: XDG log/dump path resolution (`$XDG_STATE_HOME` / `~/.local/state/CsSshClient/...` fallback).
- [ ] Validate SIGUSR1 dump-and-exit path (safe handler, single-flight, artifact written, bounded exit behavior as documented).
- [ ] Validate Unix permissions: log/dump dirs `0700`, files `0600` where supported.
- [ ] Validate createdump env/readiness text only (no forced destructive crash unless explicitly chosen); confirm diagnostics readiness reporting.
- [ ] Validate diagnostic bundle export on Linux (manifest/snapshot/tail/logs/dumps paths normalized; no raw secret/path leaks; native dump opt-in remains opt-in).
- [ ] Record evidence (commands, pass/fail, artifact paths/permissions) in todo/notes; no sensitive dump contents committed.

### B. Glyph buffer drift / deterministic rendering tests (qA)

- [ ] Reproduce/diagnose `GlyphRenderTests.SampleText_CapturesPngWithGlyphPixels` drift on Linux with cell/hex diagnostics (buffer rows, cols/rows, cursor, codepoints/width/attrs, input bytes).
- [ ] Confirm root cause boundary (XtermSharp engine/reflow/resize race vs Desktop harness/font/arrange/capture timing).
- [ ] Implement deterministic test harness: bundled SIL OFL monospace font (`avares://` in test project), seeded UTF-8 fixture (no host MOTD/banner), pinned grid/arrange-before-assert, frame pump (`RunJobs` + `ForceRenderTimerTick`).
- [ ] Assert buffer state before Skia pixels; use structural ink/luminance threshold (no exact cross-OS PNG hash).
- [ ] Add/keep a narrow diagnostic test for right-margin/resize overwrite signature (`... PREEMPn`) where it belongs (engine or Desktop harness) per ownership decision.
- [ ] Remove/replace skip only after deterministic green on Windows + Linux rig.

### C. SSH.NET cancellation/timeout hardening (qB)

- [ ] Audit current connect/cancel path against qB findings (DNS preflight, finite `ConnectionInfo.Timeout`, caller unblock, single-owner dispose, no concurrent dispose).
- [ ] Apply minimal hardening where gaps remain (do not fork SSH.NET): bounded timeout clamp, `WaitAsync`/cooperative caller cancel pattern, owner-guarded background cleanup, no redundant `Disconnect()` before `Dispose()`.
- [ ] Keep/extend `LoopbackSshTarpitServer`-style non-flaky mid-handshake cancel tests (barrier after banner/KEX reached; assert quick caller unblock; assert no unobserved task exceptions/leaks).
- [ ] Recheck SSH.NET version/release notes only for relevant fixes (`#1851` etc.); no upgrade unless justified.

### D. OS-aware agent/socket tests (qC)

- [ ] Split/confirm protocol-framing tests (cross-platform) vs OS transport tests.
- [ ] Windows: keep/adjust named-pipe busy/connect semantics tests (`ERROR_PIPE_BUSY`) with explicit platform guard.
- [ ] Linux/Unix: add/adjust `AF_UNIX` agent tests using short temp socket paths (<104 bytes), no `SSH_AUTH_SOCK` assumption; cover missing socket fast-fail, stale socket, accept-starved/sign-stall timeout fallback, restrictive perms where safe/not-root.
- [ ] Add explicit precondition skips (agent unavailable / no GUI confirmation / unsupported AF_UNIX) with reason.

### E. Linux/macOS runtime reliability & smoke matrix (qD)

- [ ] Add/refresh Linux env diagnostics capture for flaky/headless failures (locale, fonts/fc-match, dotnet, kernel/WSL, tty, DISPLAY/WAYLAND/DBUS, Skia font resolution).
- [ ] Ensure Linux publish/smoke recipe is documented/runnable (opt-in): publish, `--version/--help`, `ldd libSkiaSharp.so`, fontconfig presence, crash-dump readiness/SIGUSR1 path.
- [ ] Keep macOS as compile/layout-verified unless runner available; document exact smoke commands/checks.
- [ ] Do not make live rig/WSL smoke a blocking PR gate by default; wire via `tools/dev.ps1` / explicit scripts.

### F. Test strategy / skip governance (qE)

- [ ] Classify touched tests into Tier 1 hard gate / Tier 2 opt-in rig-manual / Tier 3 platform-skipped with justification.
- [ ] Replace ad-hoc skips for this area with governed metadata (issue/work-item + reason + expiry) where deferral is temporary.
- [ ] Add/extend TRX skip-audit script/check (`tools/audit.ps1` or dedicated script) to fail on untracked skips / expired deferrals / over-budget deferred skips.
- [ ] Ensure every platform-skipped transport case has cross-OS parity coverage where meaningful.

## Test plan (required before done)

- [ ] `dotnet build CsSshClient.slnx -c Debug` clean (0 warnings).
- [ ] `dotnet test` Core/Ssh/Desktop suites passing on Windows.
- [ ] Linux rig (Debian `pwshdotnet@192.168.0.12`) filtered runs for: glyph/render tests, agent/socket tests, SSH cancel/timeout tests, diagnostics XDG/SIGUSR1/perms/bundle checks.
- [ ] `XtermEscapeSequenceRunner -Strict` passes (Windows; Linux if available in rig flow) for parser/reflow isolation when glyph drift touches engine.
- [ ] Record Linux evidence (commands + summarized outcomes + artifact existence/permission checks).

## Risks / notes

- Glyph drift may require XtermSharp.Net engine/control fix (coordinate with XtermSharp 0.2.5) before CsSshClient test can be unskipped.
- SSH.NET 2026.0.1 cannot observe cancellation during KEX wait; do not claim it can. Bound by timeout and owner cleanup.
- Native dumps/cores may contain secrets from process memory; keep opt-in.
- Headless Linux environments may lack DBUS/X11/Wayland/SSH agent; tests must skip with explicit reason, not fail noisily.
- `xunit.v3` must remain pinned compatible with `Avalonia.Headless.XUnit 12.1.6` (do not upgrade to 4.x without verifying).

## Out of scope

- New SSH protocol features / SFTP browser / vault / tunnels UI.
- SSH.NET fork.
- Always-on telemetry / OTLP upload.
- Making macOS manual validation a hard gate before this version (unless runner becomes available).
