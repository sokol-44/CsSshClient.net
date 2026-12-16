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
- [x] Windows: named-pipe busy/connect semantics kept with explicit platform guard (`Open_PipeBusy_TimesOutCleanly`).
- [x] Linux/Unix: added `AF_UNIX` agent tests (missing socket fast-fail, stale socket, wedged I/O timeout, restrictive perms) with short temp paths and explicit OS/root skips.
- [x] Audited agent tests: mock/scripted transports or explicit precondition skips; no live-agent dependency. Linux-rig validation pending.

### E. Linux/macOS runtime reliability & smoke matrix (qD)

- [x] Added Linux env diagnostics capture script (`tools/linux-env-diagnostics.sh`) for locale/fonts/fc-match/dotnet/kernel/WSL/tty/DISPLAY/WAYLAND/DBUS/SSH_AUTH_SOCK presence.
- [x] Added opt-in Linux smoke script (`tools/linux-smoke.sh`) with build + targeted tests + publish/ldd/help command hints.
- [x] Documented macOS compile/layout-verified checklist in `tools-to-install.md` (no hard gate unless runner exists).
- [x] Ran scripts on Linux rig and recorded evidence (2026-12-16).

### F. Test strategy / skip governance (qE)

- [x] Classified touched agent tests into Tier 1 deterministic and Tier 3 platform-precondition skips.
- [x] Added TRX skip-audit script (`tools/check-skipped-tests.ps1`) + allowlist (`tools/skip-allowlist.json`) with work-item/reason/expiry metadata.
- [x] Codified OS test matrix and skip policy (`docs/development/os-test-matrix.md`).
- [x] Expanded allowlist/classification from Linux TRX runs; improved cross-OS parity by resolving `ssh-keygen` via PATH (key-loading tests now run on Linux).

## Test plan (required before done)

- [x] `dotnet build CsSshClient.slnx -c Debug` clean (0 warnings) (Windows, 2026-12-16).
- [x] `dotnet test` Core/Ssh/Desktop suites passing on Windows (2026-12-16; Desktop needed stale AboutViewModel version-expectation fix `v0.2.5`->`v0.2.6`).
- [x] Linux rig (Debian `pwshdotnet@192.168.0.12`) filtered runs for: agent/socket tests, SSH cancel/timeout tests, diagnostics smoke/env. (2026-12-16: Core 191 pass; Ssh 155 pass/1 skip Windows-only pipe-busy; targeted agent/cancel/secret 29 pass/1 skip). Glyph/render Desktop test remains 1215/XtermSharp dependency-bump follow-up.
- [ ] `XtermEscapeSequenceRunner -Strict` passes (Windows; Linux if available in rig flow) for parser/reflow isolation when glyph drift touches engine. (Blocked: tool references removed `CsSshClient.Terminal.csproj` post-0.2.0 extraction; separate follow-up.)
- [x] Record Linux evidence (commands + summarized outcomes).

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

## Outcome (2026-12-16 session)

- Q6/0.2.6 Linux carry-over validated on Debian rig (evidence recorded). Dump/log file mode `0600` follow-up not requested.
- qA moved to 1215/XtermSharp 0.2.5: drift reproduced, root cause = harness cols/wrap assumption (buffer correct); deterministic XtermSharp test + hex dump + comparator/invariants landed.
- qB: `SshNetSession.ConnectAsync` hardened for ignored-cancel KEX (caller unblock + single-owner abandon/dispose) and post-connect cancel guard; existing tests pass.
- qC: Unix AF_UNIX agent failure-mode tests added with explicit OS/root precondition skips; Windows suite passes (24 pass, 4 skip).
- qD/qE: Linux env diagnostics/smoke scripts, TRX skip-audit + allowlist, and OS test matrix/skip policy codified.
- 2026-12-16 continuation: Windows build clean + Core/Ssh/Desktop tests green (fixed stale `AboutViewModelTests` v0.2.5->v0.2.6). Linux rig (`pwshdotnet@192.168.0.12`, Debian, .NET 10.0.404) smoke/env diagnostics run; targeted agent/cancel/secret 29 pass/1 skip (Windows-only pipe-busy); Core 191 pass; Ssh 155 pass/1 skip. Fixed Linux key-loading test parity by resolving `ssh-keygen` via PATH (16 tests now run on Linux instead of skipping).
- XtermSharp.Net `v0.2.5` tagged/pushed (1215 fix); CsSshClient bumped `XtermSharp.Net.Avalonia` `[0.2.3]` -> `[0.2.6]` (NuGet available). No Desktop GlyphRenderTests exists to unskip (XtermSharp.Avalonia.Tests covers fixed case).
- Remaining: `XtermEscapeSequenceRunner -Strict` blocked by stale tool reference to removed `CsSshClient.Terminal.csproj` (separate follow-up); SSH.NET #1851 recheck on upgrade; 0.2.7 changelog/version bump when shipping.
