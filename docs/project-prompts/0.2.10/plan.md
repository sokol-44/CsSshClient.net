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

- [ ] `dotnet restore CsSshClient.slnx`
- [ ] `dotnet build CsSshClient.slnx -c Debug`
- [ ] `dotnet test tests/CsSshClient.Core.Tests/CsSshClient.Core.Tests.csproj -c Debug`
- [ ] `dotnet test tests/CsSshClient.Ssh.Tests/CsSshClient.Ssh.Tests.csproj -c Debug`
- [ ] `dotnet test tests/CsSshClient.Desktop.Tests/CsSshClient.Desktop.Tests.csproj -c Debug`
- [ ] Record results/skipped bumps in todo/spec.

## Risks / notes

- Keep scope to dependency bumps + compatibility verification; no unrelated feature/refactor work.
- If a dependency bump requires code changes beyond trivial compatibility fixes, document and make a decision before expanding scope.

## Outcome / evidence

- (pending)
