# Task Log: 0.1.38 — Fix hangs and live rig PNG capture

Spec: `docs/project-prompts/0.1.38-fix-hangs-and-rig-capture.md`
Gap source: `docs/todo/todo-rig-render-capture.md`
Predecessor: 0.1.37 tagged `v0.1.37` -> `d124cc5` (no re-tag).

## Research gate (before T1/T4; no blind tool/flag probing)
- [x] `EventWaitHandle` named-event semantics (`Global\` prefix, `OpenExisting`/`TryOpenExisting`, `Set`, scope/security) — Microsoft Learn
- [x] `PosixSignalRegistration` SIGUSR1 handler constraints: set flag, I/O off-handler — Microsoft Learn
- [x] `Process.WaitForExit`/`Kill(entireProcessTree)`, `ReadToEndAsync(CancellationToken)` — Microsoft Learn
- [x] MSB3021 cause (`Microsoft.NET.Publish.targets`, locked `release/debug` DLL)
- [ ] Avalonia `SetupWithLifetime` vs `SetupWithoutStarting` — only if T1 pins hang in `EnsureHeadless()` (T3 gate)

## T1 — version bump + pinpoint hang with stage timestamps [ ]
- [ ] `Directory.Build.props`: 0.1.37 -> 0.1.38
- [ ] `RenderPngCapture`: timestamped stage markers (`headless ready`, `ssh.exe start`, `stdout drain`, `stderr drain`, `WaitForExit`, `render`, `save`) to stdout + Core `DebugLog`; whole scenario bounded by `CancellationToken` + overall deadline (30 s default); fail fast
- [ ] No secrets / agent socket paths in diagnostics
- Acceptance: failing scenario names the exact stage; no unbounded wait; build 0 warnings
- Verification: `dotnet build CsSshClient.slnx -c Debug`; commit `Milestone 0.1.38 - T1 <short comment>`

## T2 — fail-fast capture + OpenSSH auth (T2) [ ]
- [ ] `ssh.exe -o BatchMode=yes -o PasswordAuthentication=no -o KbdInteractiveAuthentication=no -o ConnectTimeout=10 -o IdentitiesOnly=yes -i <rig key> pwshdotnet@192.168.0.12 'uname -a'`; no SSH.NET agent signing
- [ ] Bounded stdout/stderr drain + `WaitForExit(30000)` + kill child on timeout; feed stdout bytes into `TerminalBridge` -> `TerminalControl`; headless frame -> `tools/.rig/render/live-uname.png`
- [ ] Assertions: buffer starts `Linux debian2 6.12.111+deb13-amd64 #1 SMP PREEMPT_D`; non-background pixels in expected cell rectangles; no tofu / stroke-only signature; prints PASS/FAIL + PNG path
- Rejected: in-proc agent server (`agent-custom-pipe`), requiring all GUI clients closed
- Acceptance: scenario PASS on LAN rig; build 0 warnings
- Verification: `dev.ps1 rig -Scenario render-png`; commit `Milestone 0.1.38 - T2 <short comment>`

## T3 — headless bootstrap verification (conditional) [~]
- [ ] Run only if T1 proves hang in `EnsureHeadless()`; plain console comparison `SetupWithLifetime` vs `SetupWithoutStarting` + dispatcher loop; keep reliable variant
- [ ] If hang proven elsewhere: skip, record reason in this task log; no speculative rewrite
- Acceptance: no speculative Avalonia bootstrap rewrite
- Verification: focused capture green if run; commit `Milestone 0.1.38 - T3 <short comment>` only if work performed

## T4 — dump-and-exit signal: Windows named event + Unix SIGUSR1 [ ]
- [ ] Windows: named event `Global\CsSshClient_DumpAndExit`, listened from startup in `CsSshClient.Desktop.exe` and `RigProbe`
- [ ] Unix: `PosixSignalRegistration(SIGUSR1)` in both; handler sets flag, dump written off-handler, then exit
- [ ] Shared dump writer; both platforms converge; dump = stage/state, thread activity, DebugLog ring tail, version/RID; no secrets, agent paths redacted; destination gitignored `tools/.dumps/` + one stdout line
- [ ] Wrappers: signal -> bounded wait 5-10 s -> verify exit -> force-kill only then; record ignored-signal case
- Rejected: `WM_CLOSE`, CLI `--dump-and-exit` sentinel file
- Acceptance: integration test signals live instance, dump file + clean exit; ignored-signal path recorded
- Verification: build 0 warnings; commit `Milestone 0.1.38 - T4 <short comment>`

### Checkpoint: after T1-T4
- [ ] Build 0 warnings; focused tests green; hang pinpointed; signal path proven on Windows (Unix manual)

## T5 — `--watchdog-timeout` + `--crash-dump` [ ]
- [ ] Desktop + RigProbe: `--watchdog-timeout=<seconds>` -> shared dump-and-exit on deadline; `--crash-dump` -> same handler on unhandled crash
- [ ] No duplicate dump logic; parse via Core `CommandLineParser` whitelist (BCL-only); invalid -> exit 2; never persisted to `sessions.json`
- Acceptance: flag-parse unit tests; bounded run produces dump; invalid flags exit 2; no secrets in dump
- Verification: commit `Milestone 0.1.38 - T5 <short comment>`

## T6 — pre-publish guard + signal-aware wrappers [ ]
- [ ] `tools/dev-lib/build.ps1`: before publish detect running `CsSshClient.Desktop.exe` under `release/debug`; actionable error with PID + platform signal instruction; no raw `MSB3021`
- [ ] `tools/dev-lib/rig.ps1`: same detection before capture; signal instead of parallel debugging
- Acceptance: simulated locked DLL -> clear error; manual kill + rerun remains immediate workaround
- Verification: build 0 warnings; commit `Milestone 0.1.38 - T6 <short comment>`

## T7 — docs + gap-register closure + tag [ ]
- [ ] After live PASS: `docs/project-prompts/0.1.37/todo.md` T5 `[~]` -> `[x]`; `docs/todo/todo-rig-render-capture.md` -> closed; do NOT re-tag `v0.1.37`
- [ ] Sync `docs/changelog.md`, `AGENTS.md`, `docs/usage.md`, `docs/development/dev-commands.md`, `docs/references.md`, `README.md` as needed
- [ ] Tag `v0.1.38` on final task commit
- Acceptance: `git diff --check` clean; no secret in docs
- Verification: commit `Milestone 0.1.38 - T7 <short comment>`

## Final checkpoint
- [ ] `dotnet build CsSshClient.slnx -c Debug` 0 warnings
- [ ] `dotnet test CsSshClient.slnx --no-build --filter "FullyQualifiedName!~FuzzCrashRegressionTests"` green (764 baseline + new tests; 12 pre-existing fuzz-artifact failures excluded)
- [ ] `dev.ps1 rig -Scenario render-png` PASS within bounded deadline; PNG exists; stage timestamps show no hang
- [ ] Windows signal integration PASS; Unix SIGUSR1 manual validation recorded (not CI)
- [ ] `build-ok ... files=237 version=CsSshClient 0.1.38.0` after signal+exit
- [ ] Tag `v0.1.38`; LAST STEP (user): inspect `tools/.rig/render/live-uname.png` visually
