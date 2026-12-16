# 0.2.7 Prompt - Linux test parity, cross-platform reliability & 0.2.6 Linux validation

Use these source materials:
- `../../../../docs/work-items/20261213-1206-linux-test-parity-and-cross-platform-reliability/` (main work item; qA-qE research answered)
- `../0.2.6/` (0.2.6 diagnostics/crash-dump delivery; Linux code paths supported but untested)

Implement CsSshClient.net 0.2.7 as a cross-platform reliability/test-parity release (no SSH protocol feature expansion). Must-do: make Linux test/runtime behavior deterministic and evidence-backed on the Debian rig; keep Windows green.

Deliver:
- A: Linux test parity closure from work item 20261213-1206 - fix/deflake or explicitly gate remaining Linux failures with governed skips (issue/work-item link + expiry/reason), not silent green.
- B: Glyph buffer-text drift (`GlyphRenderTests.SampleText_CapturesPngWithGlyphPixels`, `... PREEMPn`) root-caused and fixed with deterministic test (pinned font/seeded UTF-8 fixture/buffer-first assertions); coordinate XtermSharp.Net 0.2.5 engine/control fix if needed. Diagnostic/comparison tooling tracked in `../../../../docs/work-items/20261213-1215-glyph-rendering-comparison-harness/`.
- C: SSH.NET 2026.0.1 cancellation/timeout hardening per qB: keep finite `ConnectionInfo.Timeout`, pre-flight cancellable DNS where applicable, caller-unblock (`WaitAsync`/bounded wait) + single-owner disposal; no concurrent `SshClient.Dispose()` races; no redundant `Disconnect()` before `Dispose()`.
- D: OS-aware agent/socket tests per qC: Windows named-pipe busy semantics and Unix `AF_UNIX` `SSH_AUTH_SOCK` semantics covered separately with explicit precondition skips; no `SSH_AUTH_SOCK` assumption on headless rig.
- E: Linux/macOS runtime reliability + packaging smoke matrix per qD (code/recipes/scripts/docs): XDG paths, `SIGUSR1`, `0600/0700`, createdump/env/readiness, `ldd`/fontconfig checks; macOS compile/layout-verified where no runner.
- F: Validate 0.2.6 Linux-untested diagnostics paths on Linux rig (XDG log/dump dirs, SIGUSR1 dump-and-exit, Unix perms `0600/0700`, createdump env/readiness text, bundle export path resolution) and record evidence.
- G: Test strategy/governance per qE: classify hard-gate vs rig/manual vs platform-skipped; skip metadata/expiry/audit so "green because skipped" cannot hide regressions.

Guardrails:
- Build on existing code/services; do not redesign SSH/diagnostics architecture.
- No SSH.NET fork/private reflection; only safe/public APIs.
- No secrets/passwords/keys/agent material/terminal payloads in logs, tests, fixtures, or docs. Wrong-secret canaries remain high-entropy.
- `DebugLog.Level` remains `Off` by default; static-sink tests serialized.
- Keep `just` / `tools/dev.ps1` as the base command surface.
- Linux rig: `pwshdotnet@192.168.0.12` (Debian), pwsh 7.7.0, .NET 10.0.404.

Verification required before done: Debug build clean (0 warnings) + Core/Ssh/Desktop tests passing on Windows; targeted/filtered Linux rig run with evidence for touched areas (glyph, agent socket, SSH cancel, diagnostics paths). Full rig suite green or remaining skips explicitly governed and documented.

Questions/answers: `questions.md` / `answers.md` (qA-qE resolved from work item 20261213-1206; 0.2.6 Q5 Linux-validation carry-over tracked here).

Scope: only work item 1206 for CsSshClient.net 0.2.7. No unrelated fixes/features.

## Session status (2026-12-16)

- A/Q6: Linux rig validation evidence recorded (build/tests/XDG/SIGUSR1/bundle/createdump probe). File-mode `0600` follow-up not requested.
- B/qA: moved to 1215/XtermSharp 0.2.5; root cause isolated (buffer wrapped at 49 cols, no corruption). XtermSharp deterministic test/comparator/invariants landed. CsSshClient Desktop glyph unskip/bump pending.
- C/qB: `SshNetSession.ConnectAsync` hardened for ignored-cancel KEX (caller unblock + single-owner abandon/dispose) + post-connect cancel guard. Cancel/secret tests pass.
- D/qC: Unix AF_UNIX agent failure-mode tests added (missing/stale/wedged/restrictive-perms) with explicit precondition skips; Windows run 24 pass/4 skip.
- E/qD: Linux env diagnostics/smoke scripts + macOS checklist added. Linux rig run done (2026-12-16, Debian `pwshdotnet@192.168.0.12`, .NET 10.0.404): diagnostics captured; smoke build clean; targeted agent/cancel/secret 29 pass/1 skip (Windows-only pipe-busy); Core 191 pass; Ssh 155 pass/1 skip.
- F/G/qE: TRX skip-audit tool + allowlist and OS test matrix/skip policy codified. Cross-platform `ssh-keygen` resolution fixed so key-loading tests run on Linux (16 pass / 0 skip).
- Remaining: `XtermEscapeSequenceRunner -Strict` blocked by stale `CsSshClient.Terminal.csproj` reference (separate follow-up); #1851 upgrade recheck on next SSH.NET bump; Desktop glyph dependency bump/unskip after XtermSharp 0.2.5; changelog/version bump when 0.2.7 ships.
