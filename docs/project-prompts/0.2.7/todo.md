# 0.2.7 TODO - Linux test parity, cross-platform reliability & 0.2.6 Linux validation

Source: `../../../../docs/work-items/20261213-1206-linux-test-parity-and-cross-platform-reliability/` (qA-qE answered) + `../0.2.6/` (Linux untested carry-over).
Plan: `plan.md`. Questions/answers: `questions.md` / `answers.md`.

> Scope: only work item 1206 for CsSshClient.net 0.2.7. No unrelated fixes/features.

## Decisions / blockers

- [x] qA-qE research captured (work-item answers present).
- [x] 0.2.6 Linux-untested scope identified (XDG paths, SIGUSR1, `0600/0700`, createdump env readiness text only).
- [x] Q7 ownership boundary confirmed (default): XtermSharp 0.2.5 owns engine/reflow/render invariants + deterministic engine/control tests; CsSshClient 0.2.7 owns Desktop harness/rig evidence/skip-governance + dependency bump/unskip.

## A. 0.2.6 Linux validation carry-over (Debian rig)

- [x] Validate XDG log/dump path resolution on Linux (`$XDG_STATE_HOME` / fallback). (PASS on Debian rig, 0.2.6/master 583140b)
- [x] Validate SIGUSR1 dump-and-exit path (safe handler, single-flight, artifact, bounded exit). (PASS: dump written; wired-onExit harness exited with code 0)
- [x] Validate Unix permissions (`0700` dirs / `0600` files) for logs/dumps. (dirs `0700` PASS; file `0600` not requested by user after observed `664` — not fixed)
- [x] Validate createdump env/readiness text (no accidental secretful native dump committed). (PASS safe probe: createdump present; no `DOTNET_Dbg*` env; no core dump forced)
- [x] Validate diagnostic bundle export on Linux (paths normalized, manifest/snapshot/tail/logs/dumps sane). (PASS non-GUI smoke: `DiagnosticBundleService.Export` produced zip with manifest/snapshot/tail/logs/dumps)
- [x] Record evidence (commands/outcomes/artifact paths+perms) without secrets. (Top repo: `docs/work-items/20261213-1206-linux-test-parity-and-cross-platform-reliability/evidence/linux-rig-q6-2026-12-15.md`)

## B. Glyph buffer drift / deterministic rendering tests (qA, moved to 1215/0.2.5)

- [x] Reproduced on Linux rig with cell/hex diagnostics (XtermSharp 0.2.5/1215 evidence): no buffer corruption; 49-col wrap due to font metrics.
- [x] Root cause isolated: harness assumed full sample fits row 0; engine buffer was correct.
- [x] Deterministic harness fix landed in XtermSharp.Net 0.2.5 test (`SampleText_CapturesPngWithGlyphPixels`), plus cell-hex dump helper and initial comparator/invariant.
- [ ] (Deferred to 1215 future) Bundle SIL OFL font / frame pump / golden comparator polish.
- [x] Bumped `XtermSharp.Net.Avalonia` dependency to `[0.2.6]` (NuGet available). No CsSshClient Desktop `GlyphRenderTests` exists to unskip; XtermSharp.Avalonia.Tests covers the fixed case (Windows + Linux rig).

## C. SSH.NET cancellation/timeout hardening (qB)

- [x] Audited connect/cancel path (`SshNetSession.ConnectAsync`): `ConnectionInfo.Timeout` is set from `ConnectTimeout` (clamped 1..3600) — OK.
- [x] Added caller-unblock on cancel: `ConnectAsync(ct)` awaited via `WaitAsync(ct)`; on cancel abandons client/jump connector for background dispose (single-owner via `Interlocked.Exchange`) to avoid concurrent dispose during KEX where SSH.NET 2026.0.1 may not observe ct.
- [x] Existing non-flaky mid-handshake cancel test passes (`SshChecklistGapTests.CancelMidHandshake_AbortsCleanly`); failed-auth secret-redaction test passes.
- [x] Added post-connect cancellation guard before shell open.
- [x] Rechecked SSH.NET package context: repo uses SSH.NET 2026.0.1; no local proof that #1851 fixes ignored-cancel during KEX, so caller-unblock workaround retained (recheck release notes on next upgrade).

## D. OS-aware agent/socket tests (qC)

- [x] Confirm split: protocol framing (cross-platform) vs OS transport semantics (already present).
- [x] Windows named-pipe busy/connect semantics covered with platform guard (`Open_PipeBusy_TimesOutCleanly`).
- [x] Added Unix AF_UNIX missing-socket fast-fail test (`Open_UnixMissingSocket_FailsFast`) - passes on Linux, skipped on Windows.
- [x] Added Unix stale-socket and wedged-agent I/O-timeout tests (`Open_UnixStaleSocket_FailsCleanly`, `Request_UnixWedgedAgent_TimesOut`); restrictive-perms case added (`Open_UnixRestrictivePerms_FailsCleanly`, skips root/Windows).
- [x] Accept-starved connect documented as non-deterministic across Unix backlog behavior; covered by connect-timeout/wedged-I/O tests (no flaky backlog filler added).
- [x] Audited agent tests: `AgentProtocolTests`/`AgentAuthIntegrationTests` use mock/scripted transports or explicit OS precondition skips; no live-agent dependency found.

## E. Linux/macOS runtime reliability & smoke matrix (qD)

- [x] Added Linux env diagnostics capture script (`tools/linux-env-diagnostics.sh`: locale/fonts/fc-match/dotnet/kernel/WSL/tty/DISPLAY/WAYLAND/DBUS/SSH_AUTH_SOCK presence only).
- [x] Added opt-in Linux smoke script (`tools/linux-smoke.sh`: diagnostics + build + targeted tests + publish/ldd/help command hints; no secrets).
- [x] Documented macOS compile/layout-verified checklist in `tools-to-install.md` (no hard gate unless runner exists).
- [x] Ran scripts on Linux rig (`pwshdotnet@192.168.0.12`, Debian, .NET 10.0.404) 2026-12-16: env diagnostics captured (en_US.UTF-8, no DISPLAY/WAYLAND, DBUS set, no SSH_AUTH_SOCK, DejaVu Sans Mono, ldd/strace/script/gdb present); smoke build clean.

## F. Test strategy / skip governance (qE)

- [x] Classified touched agent tests: Tier 1 deterministic (mock/scripted, hard gate) vs Tier 3 platform-precondition skips (explicit OS/root guards).
- [x] Added TRX skip-audit script (`tools/check-skipped-tests.ps1`) + allowlist (`tools/skip-allowlist.json`) with work-item/reason/expiry metadata; fails on untracked/expired/invalid skips.
- [x] Expanded allowlist/classification with observed Linux skip: `Open_PipeBusy_TimesOutCleanly` (Windows-only named-pipe busy semantics) remains explicit; ssh-keygen key-loading tests reclassified as cross-platform precondition (skip only when ssh-keygen absent).
- [x] Cross-OS parity improved for ssh-keygen key-loading tests (`OpenSshKeyLoadingTests`/`KeyFileUnhappyPathTests`): resolver now uses Windows OpenSSH path or PATH `ssh-keygen`; on Linux rig 16/16 pass (previously 9 skipped due Windows-only path).

## Tests / verification (required before done)

- [x] `dotnet build CsSshClient.slnx -c Debug` clean (0 warnings) (Windows, 2026-12-16).
- [x] Windows: Core/Ssh/Desktop tests passing (2026-12-16: Core 191 pass; Ssh 152 pass/4 skip expected Unix-only; Desktop 135 pass). Fixed stale `AboutViewModelTests` version expectation (`v0.2.5` -> `v0.2.6`) blocking Desktop gate.
- [x] Linux rig (Debian `pwshdotnet@192.168.0.12`): filtered + targeted 0.2.7 runs passing (2026-12-16): `linux-smoke.sh` env diagnostics + build clean + targeted agent/cancel/secret tests 29 pass/1 skip (Windows-only pipe-busy); Core 191 pass; Ssh full 155 pass/1 skip (Windows-only pipe-busy); key-loading 16 pass/0 skip.
- [ ] `XtermEscapeSequenceRunner -Strict` passing where relevant. (Blocked: `tools/XtermEscapeSequenceRunner` still references removed `CsSshClient.Terminal.csproj` post-0.2.0 extraction; not a 1206 regression. Needs separate tool follow-up.)
- [x] Evidence recorded (no secrets) in this todo + top-level 0.2.7 prompt status. Skip-audit (`tools/check-skipped-tests.ps1`) passed: Windows Ssh TRX 4/4 tracked (Unix-only); Linux rig post-fix Ssh TRX 1/1 tracked (`Open_PipeBusy_TimesOutCleanly`); pre-fix Linux TRX 10/10 tracked.

## Docs / release hygiene

- [ ] Update `docs/usage.md` / release notes as needed for any behavior/command changes.
- [ ] Update changelog + version for 0.2.7 when implementation ships.
- [ ] Keep `just` / `tools/dev.ps1` commands working.
