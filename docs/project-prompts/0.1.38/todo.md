# Task Log: 0.1.38 — Fix hangs and live rig PNG capture

Spec: `docs/project-prompts/0.1.38-fix-hangs-and-rig-capture.md`
Gap source: `docs/todo/todo-rig-render-capture.md`
Predecessor: 0.1.37 tagged `v0.1.37` -> `d124cc5` (no re-tag).

## Research gate (before T1/T4; no blind tool/flag probing)
- [x] `EventWaitHandle` named-event semantics (`Global\` prefix, `OpenExisting`/`TryOpenExisting`, `Set`, scope/security) — Microsoft Learn
- [x] `PosixSignalRegistration` SIGUSR1 handler constraints: set flag, I/O off-handler — Microsoft Learn
- [x] `Process.WaitForExit`/`Kill(entireProcessTree)`, `ReadToEndAsync(CancellationToken)` — Microsoft Learn
- [x] MSB3021 cause (`Microsoft.NET.Publish.targets`, locked `release/debug` DLL)
- [x] Avalonia headless finding: `SetupWithoutStarting()` installs a SynchronizationContext that is never pumped here, so any `await` after it suspends forever; do all async I/O before bootstrap. `SetupWithLifetime` rewrite not needed (T3 skipped).

## T1 — version bump + pinpoint hang with stage timestamps [x]
- [ ] `Directory.Build.props`: 0.1.37 -> 0.1.38
- [ ] `RenderPngCapture`: timestamped stage markers (`headless ready`, `ssh.exe start`, `stdout drain`, `stderr drain`, `WaitForExit`, `render`, `save`) to stdout + Core `DebugLog`; whole scenario bounded by `CancellationToken` + overall deadline (30 s default); fail fast
- [ ] No secrets / agent socket paths in diagnostics
- Acceptance: failing scenario names the exact stage; no unbounded wait; build 0 warnings
- Verification: `dotnet build CsSshClient.slnx -c Debug`; commit `Milestone 0.1.38 - T1 <short comment>`

## T2 — fail-fast capture + explicit-key auth [x]
- [x] Auth (user decision 2026-12-03): `plink -batch -ssh -noagent -i C:\cygwin64\home\msokolowski\.ssh\id_ed25519_alab.ppk pwshdotnet@192.168.0.12 'uname -a'`; `--key` overrides. `ssh.exe -i id_ed25519` rejected by server; PuTTYgen Windows CLI conversion hangs on GUI confirmation; plink is the explicit-key agent-free CLI equivalent (deviation from spec's `ssh.exe`, recorded here)
- [x] Bounded stdout/stderr drain + `WaitForExitAsync(deadline)` + child kill on timeout; feed stdout into `TerminalBridge` -> `TerminalControl`; headless frame -> `tools/.rig/render/live-uname.png`
- [x] Assertions: buffer starts `Linux debian2 6.12.111+deb13-amd64 #1 SMP PREEMPT_D`; glyph pixels present in cells 0-2, >100 lit pixels in first 20 cells, cells 0/2 differ (no tofu/stroke-only signature); prints PASS/FAIL + PNG path + lit count
- [x] Root cause of the original hang: `EnsureHeadless()`/`SetupWithoutStarting()` installs an unpumped SynchronizationContext; ALL `await`s after it suspend forever. All async I/O now precedes bootstrap.
- Rejected: in-proc agent server (`agent-custom-pipe`), requiring GUI clients closed, `ssh.exe` with unauthorized OpenSSH key
- Acceptance: `PASS render-png-capture` in 4.1 s; PNG=5911 bytes lit=627; build 0 warnings; RigProbe built explicitly (not in slnx)
- Verification: `dotnet build tools/RigProbe/RigProbe.csproj -c Debug` + `dotnet run --no-build --project tools/RigProbe/RigProbe.csproj -c Debug -- render-png-capture`; commit `Milestone 0.1.38 - T2 <short comment>`

## T3 — Linux verification on the rig (user-directed, 2026-12-03) [x]
- [x] No headless bootstrap rewrite: T1/T2 pinned the hang in awaits AFTER a successful `EnsureHeadless()`, not in bootstrap.
- [x] User-directed rig run: SSH agent auth to `pwshdotnet@192.168.0.12` (`ssh.exe -v` log: `Server accepts key ... agent`, `Authenticated ... using "publickey"`); remote shell `pwsh` 7.7.0, `dotnet` 10.0.404; repo `/home/pwshdotnet/CsSshClient.net` at `3656135957c8dd978a4c006f999ac0498fb2c49f`.
- [x] `dotnet build CsSshClient.slnx -c Debug` on Linux: 0 warnings; `dotnet test --no-build --filter "FullyQualifiedName!~FuzzCrashRegressionTests"`: 762 pass, 2 fail, 9 skip (Core 157/157, Desktop 112/112, Terminal 359/360, Ssh 134/144).
- [x] Both failures proven PRE-EXISTING by running the same two tests in a clean `d124cc5` (v0.1.37) worktree on the same host: `GlyphRenderTests.SampleText_CapturesPngWithGlyphPixels` (buffer drops `_` at pos 48) and `AgentProtocolTests.Open_PipeBusy_TimesOutCleanly` (Windows named-pipe semantics). Register: `docs/todo/todo-linux-test-parity.md`.
- Acceptance: no speculative Avalonia bootstrap rewrite; Linux gaps documented without changing product code in a tagged version

## T4 — dump-and-exit signal: Windows named event + Unix SIGUSR1 [x]
- [x] Windows: named event `Global\CsSshClient_DumpAndExit`, listened from startup in `CsSshClient.Desktop.exe` and `RigProbe` (Core `DumpAndExitService`)
- [x] Unix: `PosixSignalRegistration` with raw SIGUSR1 (10 Linux / 30 macOS); handler only flags+wakes, dump written by shared consumer off-handler; context.Cancel suppresses default terminate
- [x] Shared writer: stage, thread count, version/RID, DebugLog tail (ring added; records even when Level=Off); pipe paths and secret assignments redacted; gitignored `tools/.dumps/` + one `dump: <path>` stdout line
- [x] Windows integration PASS: live Desktop PID 18644 signalled -> `dump-20261203-062633-405-18644.txt` (256 B, no secrets) -> exit code 0 within 10 s
- [x] Wrappers: signal -> bounded wait -> verify exit -> force-kill only then; ignored-signal case recorded in rig report (T6)
- [ ] Unix SIGUSR1 manual validation on Linux RID (not a CI gate)
- Rejected: `WM_CLOSE`, CLI `--dump-and-exit` sentinel file
- Verification: build 0 warnings; 12 focused Core tests green; commit `Milestone 0.1.38 - T4 <short comment>`

### Checkpoint: after T1-T4
- [x] Build 0 warnings; focused tests green; hang pinpointed (unpumped SynchronizationContext); signal path proven on Windows; live PNG PASS

## T5 — `--watchdog-timeout` + `--crash-dump` [x]
- [x] Desktop + RigProbe: strict `--watchdog-timeout=<1-3600 s>` -> shared `dumper.Trigger("watchdog")`; `--crash-dump` -> same handler from `AppDomain.UnhandledException`
- [x] No duplicate dump logic; Core `CommandLineParser` whitelist (BCL-only); invalid -> exit 2; options are diagnostic-only and absent from `ToProfile()`/JSON
- [x] Live watch: Desktop `--watchdog-timeout=3` exited code 0 and wrote `reason=watchdog` dump (PID 23272)
- Acceptance: 157 Core tests green incl. flag parse/invalid + no-persistence assertion; crash path wired, unit-tested flag only (no forced live crash)
- Verification: commit `Milestone 0.1.38 - T5 <short comment>`

## T6 — pre-publish guard + signal-aware wrappers [x]
- [x] `tools/dev-lib/_common.ps1`: shared `Invoke-DevDumpAndExit` (Windows named event / Unix `/bin/kill -USR1`, bounded wait, verify exit, force-kill last) + `Get-DevLockedProcess` (path-scoped, not just name)
- [x] `build.ps1`: before publish detect holders of `release/debug`/`release/prod`, signal them, and emit actionable error with PID + platform signal instruction if still held (no raw MSB3021)
- [x] `rig.ps1`: same detection before capture; signals, records `SIGNAL pid=... signaled=... exited=... forced=...` in the report
- [x] Verified: published client PID 18924 -> `SIGNAL ... exited=True forced=False` -> publish `build-ok ... files=237 version=CsSshClient 0.1.38.0`; rig run PID 21936 signalled then `PASS render-png-capture`; lint 0 findings
- Acceptance: no parallel debugging of a hung client; manual kill + rerun remains immediate workaround
- Verification: commit `Milestone 0.1.38 - T6 <short comment>`

## T7 — docs + gap-register closure + tag [x]
- [x] After live PASS: `docs/project-prompts/0.1.37/todo.md` T5 `[~]` -> `[x]`; `docs/todo/todo-rig-render-capture.md` -> CLOSED; did NOT re-tag `v0.1.37`
- [x] Synced `docs/changelog.md`, `AGENTS.md`, `docs/usage.md`, `docs/development/dev-commands.md`, `docs/references.md`; fixed About test expectation to `v0.1.38`
- [x] Tag `v0.1.38` on final task commit (hash recorded in changelog after tagging)
- Acceptance: `git diff --check` clean; no secret in docs
- Verification: commit `Milestone 0.1.38 - T7 <short comment>`

## Final checkpoint
- [x] `dotnet build CsSshClient.slnx -c Debug` 0 warnings; `dotnet build tools/RigProbe/RigProbe.csproj -c Debug` 0 warnings
- [x] `dotnet test CsSshClient.slnx --no-build --filter "FullyQualifiedName!~FuzzCrashRegressionTests"` 773/773 green (157 Core + 144 Ssh + 360 Terminal + 112 Desktop; 12 pre-existing fuzz-artifact failures excluded)
- [x] `dev.ps1 rig -Scenario render-png` PASS; PNG exists; stage timestamps show no hang
- [x] Windows signal integration PASS; Unix SIGUSR1 implemented, manual Linux signal validation still pending (not a CI gate); Linux build + full test run done on rig via agent SSH (T3)
- [x] User visually inspected `tools/.rig/render/live-uname.png` — readable letters, OK (2026-12-03)
- [x] `build-ok ... files=237 version=CsSshClient 0.1.38.0` after signal+exit
- [ ] Tag `v0.1.38`; LAST STEP (user): inspect `tools/.rig/render/live-uname.png` visually
