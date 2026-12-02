# Gap register: live rig render-png capture hangs (deferred, 2026-12-02)

Status: BLOCKED / deferred to a separate task. All running capture jobs were stopped on user instruction; no parallel client/agent debugging in 0.1.37.

## Scope
- Feature: `RigProbe` scenario `render-png-capture` (0.1.37 T5) — agent-only login to `pwshdotnet@192.168.0.12`, `uname -a`, headless `TerminalControl` render, PNG under `tools/.rig/render/live-uname.png`.
- Code: `tools/RigProbe/Program.cs` (`RenderPngCapture`, `EnsureHeadless`, `ProbeApp`), `tools/RigProbe/RigProbe.csproj`, `tools/dev-lib/rig.ps1` (catalog entry), spec `docs/project-prompts/0.1.37-fix-terminal-glyph-rendering.md` §5, task log `docs/project-prompts/0.1.37/todo.md` T5.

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
