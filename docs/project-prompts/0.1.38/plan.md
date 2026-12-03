# Implementation Plan: 0.1.38 — Fix hangs and live rig PNG capture

Source spec: `docs/project-prompts/0.1.38-fix-hangs-and-rig-capture.md`

## Overview
One PATCH increment: eliminate the "forever running" hang class (blocked PuTTY, SSH.NET agent auth, own rebuild via MSB3021), unblock the deferred 0.1.37 `render-png-capture` live scenario, and give both Desktop and RigProbe a dump-and-exit trigger plus bounded watchdogs. 0.1.37 is already tagged; only T5/gap closure happens here.

## Architecture Decisions
- Bounded-by-default: every stage of `RenderPngCapture` gets a timestamp and a 30 s cancellation deadline; failure names the exact stage. No unbounded `ReadToEndAsync`/`WaitForExit`.
- Auth: explicit-key, agent-free CLI. Spec's OpenSSH `ssh.exe -i` path is unusable here: the only authorized key is a PPK and Windows PuTTYgen CLI conversion blocks on a GUI confirmation. Use `plink -batch -ssh -noagent -i <ppk>` (user decision 2026-12-03); no SSH.NET agent signing (0.1.4 KeeAgent finding).
- Avalonia headless: `SetupWithoutStarting()` installs a SynchronizationContext that is never pumped; perform all async I/O before bootstrap and keep rendering entirely synchronous. No `SetupWithLifetime` rewrite (T3 skipped).
- IPC convergence: Windows named `EventWaitHandle` (`Global\CsSshClient_DumpAndExit`) and Unix `PosixSignalRegistration(SIGUSR1)` both feed ONE shared dump writer; signal handlers only set a flag, file I/O runs off-handler.
- Wrappers: signal -> bounded wait -> verify exit -> force-kill last; ignored-signal case recorded.
- Shared dump writer belongs in Core (BCL-only); no Avalonia/SSH.NET dependency. Probe and Desktop pass their own shutdown callback.
- Headless PNG regressions remain the executable gate; live rig is manual-only.

## Task List
### Phase 1: Diagnose + unblock capture
- [ ] T1 version bump + stage timestamps (30 s deadline)
- [ ] T2 OpenSSH fail-fast capture + PNG assertions
### Checkpoint: Foundation
- [ ] Build 0 warnings; hang stage identified; capture binary works

### Phase 2: Conditional + defensive runtime
- [ ] T3 conditional headless bootstrap check (skip unless T1 pins hang there)
- [ ] T4 named-event + SIGUSR1 shared dump-and-exit; signal-aware wrappers
### Checkpoint: Core Features
- [ ] Live instance dumps + exits on signal; ignored-signal recorded

### Phase 3: Watchdogs + closure
- [ ] T5 `--watchdog-timeout` / `--crash-dump`
- [ ] T6 pre-publish guard + wrapper detection
- [ ] T7 docs, gap closure, `v0.1.38` tag
### Checkpoint: Complete
- [ ] Full build/test green; live PNG PASS; user visual check pending

## Risks and Mitigations
| Risk | Impact | Mitigation |
|---|---|---|
| Hang is in `EnsureHeadless()` | T2 still hangs | T1 timestamps gate T3; no speculative rewrite |
| Rig key unavailable for explicit `-i` | T2 cannot auth | Fail fast with actionable error; use verified OpenSSH agent command as documented fallback only if user confirms |
| Signal ignored by truly stuck process | Force-kill needed | Bounded wait + verify + record, never instant kill |
| Dump leaks secret/agent path | Security regression | Allowlist content; redact; unit test no-secret assertion |
| Named event scope/security on Windows | Signal cannot attach | Research gate first; use `Global\` + OpenExisting semantics; single-user session documented |

## Resolved Questions
- Rig key: `ssh.exe -i C:\cygwin64\home\msokolowski\.ssh\id_ed25519` is NOT authorized (`Permission denied`); the authorized key is `...\.ssh\id_ed25519_alab.ppk` (plink exit 0). User approved plink fallback; `RigKeyPath` pins it and `--key` overrides.
- Headless hang: not in `EnsureHeadless()` but in awaits after it; T3 skipped.

## Notes
- `tools/RigProbe/Program.cs` (~2600 lines) stays intact; edits are localized to `RenderPngCapture`, `Main` option parsing, and startup hooks. No speculative split.
