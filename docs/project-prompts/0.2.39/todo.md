# 0.2.39 Todo - Dependency updates (XtermSharp.Net + safe NuGet bumps)

## Source work item

- User request (2026-12-30): new version of CsSshClient.net with update of all possible dependencies, especially new version of XtermSharp.Net.
- Decisions (2026-12-30): keep `Microsoft.Extensions.Logging.Abstractions` at `8.0.3` (until .NET 8 support dropped); `xunit.v3.mtp-off` major bump moved to separate project (`docs/projects/20261230-1328-xunit-v3-mtp-off-major-update/`).
- Repo spec: `docs/project-prompts/0.2.39-dependency-updates.md`

## Scope (mandatory)

- **This source work item is the only scope of this version (no unrelated fixes/features).**
- CsSshClient.net only. Dependency updates + required compatibility/docs/version changes only.

## Tasks

- [x] T1 - Version prompt setup: create `docs/project-prompts/0.2.39-dependency-updates.md`, `docs/project-prompts/0.2.39/plan.md`, `docs/project-prompts/0.2.39/todo.md`; record scope/decisions.
- [x] T2 - XtermSharp.Net update: bump `XtermSharp.Net.Avalonia` `[0.2.19]` -> `[0.2.45]` in `src/CsSshClient.Desktop/CsSshClient.Desktop.csproj`; adapt source/tests for namespace/API changes (TerminalBridge namespace move to `XtermSharp.Net.Bridge`); no behavior changes.
- [x] T3 - Safe analyzer bumps: bump `Roslynator.Analyzers` `5.1.0` -> `5.1.1` and `Meziantou.Analyzer` `3.0.359` -> `3.0.367` in `Directory.Build.props`; fix any new analyzer findings narrowly.
- [x] T4 - Version/docs/verification/tag: bump `Version` to `0.2.39`; update `docs/changelog.md` and `AGENTS.md` current state; run full gates; record evidence; create lightweight tag `v0.2.39` on the last task commit.

## Out of scope (do not do)

- [x] Do not bump `Microsoft.Extensions.Logging.Abstractions` (kept `8.0.3`).
- [x] Do not bump `xunit.v3.mtp-off` (separate project: `docs/projects/20261230-1328-xunit-v3-mtp-off-major-update/`).
- [x] Do not fix unrelated `tools/RigProbe` stale project ref / do not refresh out-of-solution tools unless required for gates.
- [x] No unrelated fixes/features.

## Verification

- [x] `dotnet build CsSshClient.slnx -c Debug` - PASS (2026-12-30, 0 warnings, 0 errors)
- [x] `dotnet test CsSshClient.slnx --no-build` - PASS (Core 200, Desktop 155, Ssh 153 passed/4 skipped Unix-only, 0 failed)
- [x] `dotnet format CsSshClient.slnx --verify-no-changes --verbosity diagnostic` - PASS (clean)
- [x] `pwsh -NoProfile -File tools/dev.ps1 check` - PASS (2026-12-30, verdict PASS, exit 0; lint/build/format/analyze/quality-report/test/check-skipped-tests=0; run `tools/.analysis/runs/20261230-134042-check`)
- [x] `pwsh -NoProfile -File tools/dev.ps1 check-security` - PASS (2026-12-30, verdict PASS, exit 0; devskim/semgrep/opengrep/audit/gitleaks/osv-scanner all 0; run `tools/.analysis/runs/20261230-134416-check-security`)

## Outcome

- Status: complete (T1-T4 done; tag `v0.2.39` created on final task commit `63bd00a` after verification).
- Source: user request (2026-12-30); decisions recorded (Logging.Abstractions keep 8.0.3; xunit major bump split out to `docs/projects/20261230-1328-xunit-v3-mtp-off-major-update/`).
- T2: `XtermSharp.Net.Avalonia` `[0.2.19]` -> `[0.2.45]`; namespace adapted to `XtermSharp.Net.Bridge`.
- T3: `Roslynator.Analyzers` `5.1.0` -> `5.1.1`, `Meziantou.Analyzer` `3.0.359` -> `3.0.367`; no new findings.
- Verification (2026-12-30): build/test/format/dev.ps1 check/check-security PASS (see Verification section).

