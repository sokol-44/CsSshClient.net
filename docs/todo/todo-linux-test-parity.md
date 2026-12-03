# Gap register: Linux-only test failures (observed 2026-12-03)

Status: OPEN / out of scope for 0.1.38 (tagged). Reproduced at v0.1.37 baseline.

## Scope
- Host: `pwshdotnet@192.168.0.12`, repo `/home/pwshdotnet/CsSshClient.net` (HEAD `3656135957c8dd978a4c006f999ac0498fb2c49f`), pwsh 7.7.0, .NET SDK 10.0.404.
- Command: `dotnet build CsSshClient.slnx -c Debug` (0 warnings), then
  `dotnet test CsSshClient.slnx --no-build --filter "FullyQualifiedName!~FuzzCrashRegressionTests"`.
- Result: 762 passed, 2 failed, 9 skipped (Core 157/157, Desktop 112/112,
  Terminal 359/360, Ssh 134/144 with 9 skips).
- Baseline proof: both failures reproduce in a clean `git worktree` at `d124cc5`
  (v0.1.37) on the same host, so they are pre-existing and NOT caused by 0.1.38.

## Failures
1. `CsSshClient.Terminal.Tests.GlyphRenderTests.SampleText_CapturesPngWithGlyphPixels`
   — `Assert.Equal` at `GlyphRenderTests.cs:102`: buffer text is
   `"Linux debian2 6.12.111+deb13-amd64 #1 SMP PREEMPD"` instead of
   `"... PREEMPT_D"` (character at position 48 differs). Root cause unconfirmed.
2. `CsSshClient.Ssh.Tests.AgentProtocolTests.Open_PipeBusy_TimesOutCleanly`
   — `Assert.Throws<SshAgentException>` at `AgentProtocolTests.cs:190`: no
   exception on Linux. Test constructs a Windows `\\.\pipe\...` endpoint and
   depends on Windows `ERROR_PIPE_BUSY` semantics; no Unix guard.

## Needed changes (future version)
- Add OS guards or OS-specific expectations to the two tests; do not change
  product code inside a tagged version.
- Re-run the full filtered suite on the rig after the fix and record counts.
- Consider a documented Linux test gate only once both failures are resolved.
- Local-only rig access recipe: `.serena/memories/rig-pwshdotnet-access.md`
  (gitignored; never commit).
