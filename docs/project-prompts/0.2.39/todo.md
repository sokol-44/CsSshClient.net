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
- [ ] T2 - XtermSharp.Net update: bump `XtermSharp.Net.Avalonia` `[0.2.19]` -> `[0.2.45]` in `src/CsSshClient.Desktop/CsSshClient.Desktop.csproj`; adapt source/tests for namespace/API changes (TerminalBridge namespace move to `XtermSharp.Net.Bridge`); no behavior changes.
- [ ] T3 - Safe analyzer bumps: bump `Roslynator.Analyzers` `5.1.0` -> `5.1.1` and `Meziantou.Analyzer` `3.0.359` -> `3.0.367` in `Directory.Build.props`; fix any new analyzer findings narrowly.
- [ ] T4 - Version/docs/verification/tag: bump `Version` to `0.2.39`; update `docs/changelog.md` and `AGENTS.md` current state; run full gates; record evidence; create lightweight tag `v0.2.39` on the last task commit.

## Out of scope (do not do)

- [ ] Do not bump `Microsoft.Extensions.Logging.Abstractions` (keep `8.0.3`).
- [ ] Do not bump `xunit.v3.mtp-off` (separate project).
- [ ] Do not fix unrelated `tools/RigProbe` stale project ref / do not refresh out-of-solution tools unless required for gates.
- [ ] No unrelated fixes/features.

## Verification

- [ ] `dotnet build CsSshClient.slnx -c Debug`
- [ ] `dotnet test CsSshClient.slnx --no-build`
- [ ] `dotnet format CsSshClient.slnx --verify-no-changes --verbosity diagnostic`
- [ ] `pwsh -NoProfile -File tools/dev.ps1 check`
- [ ] `pwsh -NoProfile -File tools/dev.ps1 check-security` (recommended)

## Outcome

- Status: planned (T1 docs created 2026-12-30; implementation not started).
- Source: user request (2026-12-30); decisions recorded (Logging.Abstractions keep 8.0.3; xunit major bump split out).
