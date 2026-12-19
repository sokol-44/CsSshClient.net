# 0.2.10 Plan - Avalonia 12.2.2 bump + dependency updates (20260610 follow-up)

Version: CsSshClient.net 0.2.10 (dependency compatibility bump/maintenance).
Current shipped version at plan time: 0.2.9 (`Directory.Build.props` / changelog).
Source work item (primary): `../../../../docs/work-items/20260610-2041-visual-reflow-erase/`.

## Scope (only scope of this version)

- Primary: work item 20260610 remaining Avalonia 12.2.x bump/check follow-up.
- Additional bounded scope (this version only): update other dependencies/libraries to latest compatible versions where possible.
- No unrelated product fixes/features.
- Visual golden harness backlog is moved to `20261213-1215-glyph-rendering-comparison-harness` and is explicitly out of scope.

## Goal

Bump Avalonia packages to newest 12.2.x (currently 12.2.2, verified 2026-12-19 via NuGet flat container index), update other compatible dependencies/libraries where possible, and confirm CsSshClient.net builds/tests cleanly.

## Current state (verified 2026-12-19)

- `src/CsSshClient.Desktop/CsSshClient.Desktop.csproj`: `Avalonia.Desktop` / `Avalonia.Fonts.Inter` / `Avalonia.Themes.Fluent` = `12.2.1`.
- `XtermSharp.Net.Avalonia` package is `[0.2.7]`; XtermSharp.Net 0.2.9 (Avalonia 12.2.2 + compatible dep bumps) is completed/tagged/pushed (`v0.2.9`) — bump CsSshClient to `[0.2.9]` when package is available.
- Other NuGet dependencies are versioned inline in project files (no central `Directory.Packages.props`).

## Plan

### A. Version/check

- [ ] Confirm newest Avalonia 12.2.x (NuGet) before bump; record chosen version.
- [ ] Inventory current NuGet dependency versions (Desktop/Core/Ssh/Tests/tools) and identify latest compatible updates.
- [ ] Check XtermSharp.Net companion version (`XtermSharp.Net/docs/project-prompts/0.2.9/`) for coordinated Avalonia bump status.

### B. Bump/update

- [ ] Update `Avalonia.Desktop`, `Avalonia.Fonts.Inter`, `Avalonia.Themes.Fluent` to chosen 12.2.x version.
- [ ] Update `XtermSharp.Net.Avalonia` `[0.2.7]` -> `[0.2.9]` (align with completed XtermSharp.Net 0.2.9).
- [ ] Update other dependencies/libraries to latest compatible versions where possible (prefer safe/minor/patch; avoid breaking major jumps without evidence).
- [ ] Keep changes minimal and compatible; if a bump is risky/incompatible, record and skip it (do not widen scope into code rewrites).

### C. Verification

- [x] `dotnet restore CsSshClient.slnx` (PASS)
- [x] `dotnet build CsSshClient.slnx -c Debug` (PASS, 0 warnings, 0 errors)
- [x] `dotnet test CsSshClient.slnx -c Debug --no-build` (PASS: Core 191 passed; Ssh 152 passed, 4 skipped; Desktop 146 passed; total 489 passed, 4 skipped, 0 failed)
- [x] Record results/skipped bumps in todo/spec.

## Risks / notes

- Kept scope to dependency bumps + compatibility verification; no unrelated feature/refactor work.
- Analyzer major bumps (Roslynator 5.1.0, VS.Threading 18.13.4) deferred to avoid new warnings under TreatWarningsAsErrors.
- `Microsoft.Extensions.Logging.Abstractions` kept at 8.0.3 (pinned to SSH.NET dependency).

## Outcome / evidence

- 2026-12-19: Avalonia bumped to 12.2.2 (Desktop + Desktop.Tests + RigProbe).
- 2026-12-19: `XtermSharp.Net.Avalonia` bumped `[0.2.7]` -> `[0.2.9]` (NuGet ready).
- 2026-12-19: Other compatible bumps: `Microsoft.Diagnostics.Runtime` 4.0.722401 -> 4.2.751201, `Microsoft.Extensions.TimeProvider.Testing` 11.0.1 -> 11.1.0, `xunit.runner.visualstudio` 4.0.1 -> 4.0.2 (Core.Tests), `SharpFuzz` 2.2.0 -> 2.3.0.
- 2026-12-19: Build PASS (0 warnings/errors). Tests PASS (489 passed, 4 skipped, 0 failed).
