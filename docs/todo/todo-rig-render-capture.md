# Gap register: live rig render-png capture hangs 

Status: BLOCKED / deferred to a separate task. All running capture jobs were stopped on user instruction; no parallel client/agent debugging in 0.1.37.

## Scope
- Feature: `RigProbe` scenario `render-png-capture` (0.1.37 T5) — agent-only login to `pwshdotnet@192.168.0.12`, `uname -a`, headless `TerminalControl` render, PNG under `tools/.rig/render/live-uname.png`.
- Product-side problem in scope: CsSshClient.net can stay alive indefinitely ("forever running") and then block other clients and its own rebuild. Evidence in this file: the 30/11 stale instance (PID 11224) plus the 02.12 instance (PID 25728); the latter locked `release\debug\CsSshClient.Desktop.dll` and caused `MSB3021` in `Microsoft.NET.Publish.targets` during `pwsh -NoProfile -File tools/dev.ps1 build -Config Debug`. Killing that process made the same publish succeed (`build-ok ... files=237 version=CsSshClient 0.1.37.0`). While such an instance holds the agent pipe, PuTTY and SSH.NET agent auth hang; the hung RigProbe capture is the same class of problem.
- User-proposed debugging features for this class of problem (see Needed changes #6): a `--watchdog-timeout` self-kill that saves current state/trace, and a `--crash-dump` that saves equivalent state on crash — both intended to locate where the app hangs/crashes, including the "forever running" UI process.
- Code: `tools/RigProbe/Program.cs` (`RenderPngCapture`, `EnsureHeadless`, `ProbeApp`), `tools/RigProbe/RigProbe.csproj`, `tools/dev-lib/rig.ps1` (catalog entry), `tools/dev-lib/build.ps1` (publish into `release/debug`), spec `docs/project-prompts/0.1.37-fix-terminal-glyph-rendering.md` §5, task log `docs/project-prompts/0.1.37/todo.md` T5.

## Observed facts (no re-discovery)
- User report 2026-12-02: starting PuTTY while CsSshClient.net was running hung until CsSshClient.net was closed; agent access suspected. Two `CsSshClient.Desktop.exe` processes were found: PID 11224 started 30.11.2026 15:55:30 (`release\debug`), PID 25728 started 02.12.2026 20:12:37. Stale PID 11224 was killed; PID 25728 was left running. User later closed PuTTY.
- SSH.NET path: original `RenderPngCapture` used `SshNetSession.ConnectAsync` with system agent (`IdentityAgent = null`); it hung indefinitely at `ConnectAsync` (no output past "connecting with agent auth"). Job killed. Matches 0.1.4 finding that the host's KeeAgent pipe/service can block agent operations.
- OpenSSH path verified twice from shell: `C:\Windows\System32\OpenSSH\ssh.exe -o BatchMode=yes -o PasswordAuthentication=no -o KbdInteractiveAuthentication=no -o ConnectTimeout=10 pwshdotnet@192.168.0.12 'whoami; uname -a'` -> `pwshdotnet` + `Linux debian2 6.12.111+deb13-amd64 #1 SMP PREEMPT_DYNAMIC Debian 6.12.111-1 (2026-09-28) x86_64 GNU/Linux`, exit 0. Agent login itself works when no other client holds the pipe.
- Rewritten scenario uses `Process.Start(ssh.exe)` + `ReadToEndAsync` + `WaitForExit(30000)`. Last run output stopped after `render-png: headless ready; starting ssh.exe`; build succeeded with 0 warnings. Exact blocking stage (Process.Start / stdout drain / WaitForExit / later render) is UNCONFIRMED — do not assume.
- Earlier runs with the SSH.NET path printed `render-png: bootstrapping headless Skia` then `render-png: connecting with agent auth`, so `EnsureHeadless()` (`AppBuilder.Configure<ProbeApp>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }).SetupWithoutStarting()`) did complete at least once.
- Headless in-process capture in `tests/CsSshClient.Terminal.Tests/GlyphRenderTests.cs` works reliably; `tools/.rig/render/baseline-sample.png` renders the real-host banner readably after the 0.1.37 glyph fix.
- `pwsh -NoProfile -File tools/dev.ps1 rig -List` reports 50 scenarios incl. `render-png-capture`; its `BASELINE 39/39` line is historical, not the catalog count.

## Needed changes (next task)
1. Pinpoint the hang with stage-by-stage timestamps or a bounded `CancellationToken` around the whole scenario; make `RenderPngCapture` fail fast instead of hanging (`ConnectTimeout`, `WaitForExit`, async kill).
2. Decide auth strategy: reuse the in-proc agent server from `agent-custom-pipe` with rig keys, or require all GUI/Avalonia clients to be closed before running, or use OpenSSH CLI with explicit `-i`. Do not run SSH.NET agent signing while another client holds the pipe.
3. Verify headless Avalonia bootstrap in a plain console app (`SetupWithLifetime` vs `SetupWithoutStarting`, dispatcher loop) — only if the hang is proven to be there.
4. Once PASS, inspect `tools/.rig/render/live-uname.png` (final user visual check), then update `docs/project-prompts/0.1.37/todo.md` T5 and close 0.1.37 with tag `v0.1.37`.
5. Until then: headless PNG regressions are the executable gate; live rig scenario is manual-only and never a CI gate.
6. User-proposed (2026-12-02) debug-build features for the "forever running" / hang / crash class of problems:
  - `--watchdog-timeout=xx`: self-kill after the timeout while saving current state/trace (file or stdout) so the hang location is visible for debugging/fixing.
  - `--crash-dump`: on crash, dump equivalent state (file or stdout) so the crash location is visible for debugging/fixing.
  - Apply to the UI process as well as RigProbe; the stale `release\debug\CsSshClient.Desktop.exe` is an instance of the same failure mode.
7. Add a pre-publish guard in `tools/dev-lib/build.ps1` that detects a running `CsSshClient.Desktop.exe` holding `release/debug/*.dll` and reports a clear actionable error instead of raw `MSB3021`; keep the manual kill + rerun as the immediate workaround.

