# 0.2.39 Plan - Dependency updates (XtermSharp.Net + safe NuGet bumps)

## Source work item

- User request (2026-12-30): new version of CsSshClient.net with update of all possible dependencies, especially new version of XtermSharp.Net.
- Decisions (2026-12-30):
  - `Microsoft.Extensions.Logging.Abstractions`: keep `8.0.3` until .NET 8 support is dropped.
  - `xunit.v3.mtp-off` major bump (3.2.2 -> 4.0.4): separate project item, out of this version (`docs/projects/20261230-1328-xunit-v3-mtp-off-major-update/`).
- Repo spec: `docs/project-prompts/0.2.39-dependency-updates.md`

## Scope (mandatory)

- **This source work item is the only scope of this version (no unrelated fixes/features).**
- CsSshClient.net only. No XtermSharp.Net source changes.
- Dependency updates + only required compatibility/doc/version adjustments.

## Current state (verified 2026-12-30)

- Current version: `0.2.38` (`Directory.Build.props`, tag `v0.2.38`).
- XtermSharp package in Desktop: `XtermSharp.Net.Avalonia` `[0.2.19]`.
- XtermSharp latest published: `0.2.45` (NuGet + GitHub release workflow green for `v0.2.45`).
- Latest stable nuget.org (checked 2026-12-30): `Roslynator.Analyzers` 5.1.1, `Meziantou.Analyzer` 3.0.367; other in-scope packages already latest/stable.
- Known XtermSharp breaking change relevant here: `TerminalBridge`/`SearchMatchInfo` moved from `XtermSharp.Net.Avalonia.Bridge` to `XtermSharp.Net.Bridge` (core); compat type-forwarders exist, but source should use the new namespace.

## Dependency matrix (in scope)

| Dependency | Current | Target | Notes |
|---|---:|---:|---|
| `XtermSharp.Net.Avalonia` | `[0.2.19]` | `[0.2.45]` | Primary. Brings `XtermSharp.Net`/`.Skia`/`.Fonts.Universal` 0.2.45. Keep exact-pin style. |
| `Roslynator.Analyzers` | `5.1.0` | `5.1.1` | Stable patch. |
| `Meziantou.Analyzer` | `3.0.359` | `3.0.367` | Stable. |

## Explicitly out of scope

- `Microsoft.Extensions.Logging.Abstractions` (keep `8.0.3` until .NET 8 support dropped).
- `xunit.v3.mtp-off` major bump (separate project item).
- Out-of-solution tools (`tools/RigProbe` stale `CsSshClient.Terminal` reference, Benchmarks refresh) unless required for solution gates.
- Preview packages (BenchmarkDotNet 0.16.0-preview.2 not used).

## Phased tasks

- **T1 - Version prompt setup**: create `docs/project-prompts/0.2.39-dependency-updates.md`, `docs/project-prompts/0.2.39/plan.md`, `docs/project-prompts/0.2.39/todo.md`; record scope/decisions.
- **T2 - XtermSharp.Net update**: bump `XtermSharp.Net.Avalonia` to `[0.2.45]`; update code/tests for namespace/API changes (prefer `using XtermSharp.Net.Bridge;`); keep behavior unchanged.
- **T3 - Safe analyzer bumps**: bump `Roslynator.Analyzers` to `5.1.1` and `Meziantou.Analyzer` to `3.0.367`; fix any new analyzer findings without behavior changes.
- **T4 - Version/docs/verification/tag**: bump `Version` to `0.2.39`; update `docs/changelog.md` and `AGENTS.md` current state; run full gates; record evidence; commit per Tx; create lightweight tag `v0.2.39` on the last task commit (after green verification).

## Files expected to change (guidance)

- `Directory.Build.props` (Version + analyzer package versions)
- `src/CsSshClient.Desktop/CsSshClient.Desktop.csproj` (XtermSharp package version/comment)
- `src/CsSshClient.Desktop/Views/TerminalView.axaml.cs` (namespace/use update if needed)
- `src/CsSshClient.Desktop/ViewModels/TerminalViewModel.cs` (namespace/use update if needed)
- `tests/CsSshClient.Desktop.Tests/*` files referencing `XtermSharp.Net.Avalonia.Bridge` as needed
- `AGENTS.md`
- `docs/changelog.md`
- `docs/project-prompts/0.2.39/*` and top-level spec

## Verification commands

Run from `CsSshClient.net/`:

```powershell
dotnet build CsSshClient.slnx -c Debug
dotnet test CsSshClient.slnx --no-build
dotnet format CsSshClient.slnx --verify-no-changes --verbosity diagnostic
pwsh -NoProfile -File tools/dev.ps1 check
pwsh -NoProfile -File tools/dev.ps1 check-security
```

## Risks / notes

- XtermSharp 0.2.45 is a large version jump from 0.2.19; compile first, then run full tests. Namespace move is the known breaking change; other API drift is possible but should be caught by build/tests.
- Analyzer bumps may surface new warnings (warnings-as-errors enabled) — fix narrowly.
- Do not bump `Microsoft.Extensions.Logging.Abstractions` or `xunit.v3.mtp-off` in this version (decisions recorded).

## Outcome / source references

- Status: complete (T1-T4 done; tag `v0.2.39` created on final task commit `63bd00a` after verification).
- T2: `XtermSharp.Net.Avalonia` bumped `[0.2.19]` -> `[0.2.45]`; `TerminalBridge` namespace updated to `XtermSharp.Net.Bridge` in Desktop source/tests.
- T3: `Roslynator.Analyzers` `5.1.0` -> `5.1.1`, `Meziantou.Analyzer` `3.0.359` -> `3.0.367`; build clean (no new analyzer findings).
- T4: version bumped to `0.2.39`; changelog/AGENTS updated.
- Verification (2026-12-30): `dotnet build CsSshClient.slnx -c Debug` PASS (0 warnings, 0 errors); `dotnet test CsSshClient.slnx --no-build` PASS (Core 200, Desktop 155, Ssh 153 passed/4 skipped Unix-only, 0 failed); `dotnet format CsSshClient.slnx --verify-no-changes --verbosity diagnostic` PASS (clean); `pwsh -NoProfile -File tools/dev.ps1 check` PASS (verdict PASS, exit 0; lint/build/format/analyze/quality-report/test/check-skipped-tests=0; run `tools/.analysis/runs/20261230-134042-check`); `pwsh -NoProfile -File tools/dev.ps1 check-security` PASS (verdict PASS, exit 0; devskim/semgrep/opengrep/audit/gitleaks/osv-scanner all 0; run `tools/.analysis/runs/20261230-134416-check-security`).
- Source: user request (2026-12-30) + decisions (keep Logging.Abstractions 8.0.3; xunit major bump split to `docs/projects/20261230-1328-xunit-v3-mtp-off-major-update/`).

