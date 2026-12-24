# 0.2.17 Verification evidence (T9)

Date: 2026-12-24
Branch: master

## Commands

| Command | Result | Evidence |
|---|---|---|
| `pwsh -NoProfile -File tools/dev.ps1 check` | PASS (lint=0 build=0 format=0 analyze=0 test=0) | `tools/.analysis/runs/20261224-133647-check/check-for-agent.md` |
| `pwsh -NoProfile -File tools/dev.ps1 audit` | PASS (clean, no High/Critical advisories) | `tools/.analysis/runs/20261224-133008-audit/audit-for-agent.md`; `docs/project-prompts/0.2.17/security-audit-triage.md` |
| `dotnet build CsSshClient.slnx -c Debug` | PASS (covered by check) | check run above |
| `dotnet test CsSshClient.slnx -c Debug --no-build` | PASS (covered by check) | check run above |
| `dotnet format CsSshClient.slnx --verify-no-changes` | PASS (covered by check) | check run above |

## Targeted tests during implementation

- `AgentProtocolTests` (Ssh.Tests): PASS 25/29, 4 skipped (Unix-only cases) - includes `ZeroOwnedBuffer_ClearsBytes`.
- `PathSafetyTests` (Core.Tests): PASS 4/4.
- `AboutWindowSecurityTests` (Desktop.Tests): PASS 9/9.
- `KnownHosts*` (Ssh.Tests): PASS 12/12.

## Optional / not run

- gitleaks: SKIP (not installed locally). `check-security` wrapper handles missing tool as SKIP.
- osv-scanner: SKIP (not installed locally). `check-security` wrapper handles missing tool as SKIP.
- Linux rig permission/smoke: NOT RUN in this session (no rig session used). Unix permission tests remain in codebase; prior 0.2.12 Linux rig evidence covered Unix 0600/0700 behavior.

## Notes

- First `dev.ps1 check` run failed on lint (PSScriptAnalyzer) due to `check-security.ps1` using automatic `$args` + empty catch; fixed in `0e2d8e8`, rerun PASS.
