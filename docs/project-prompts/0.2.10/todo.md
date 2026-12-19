# 0.2.10 TODO - Avalonia 12.2.2 bump + dependency updates (20260610 follow-up)

Source (primary): `../../../../docs/work-items/20260610-2041-visual-reflow-erase/`.
Plan: `plan.md`.

> Scope: only this version's bounded scope (20260610 Avalonia bump follow-up + compatible dependency/library updates). No unrelated fixes/features. Visual golden harness is moved to 1215 and out of scope.

## T1 - Bump Avalonia, XtermSharp.Net, and other compatible dependencies

- [ ] Confirm newest Avalonia 12.2.x on NuGet (2026-12-19 check: `12.2.2`).
- [ ] Inventory other NuGet dependencies and identify latest compatible updates.
- [ ] Check XtermSharp.Net 0.2.9 companion bump status (completed/tagged/pushed; NuGet ready).
- [ ] Bump `Avalonia.Desktop` `12.2.1` -> `12.2.2` (`src/CsSshClient.Desktop/CsSshClient.Desktop.csproj`).
- [ ] Bump `Avalonia.Fonts.Inter` `12.2.1` -> `12.2.2`.
- [ ] Bump `Avalonia.Themes.Fluent` `12.2.1` -> `12.2.2`.
- [ ] Bump `Avalonia.Headless.XUnit` `12.2.1` -> `12.2.2` (`tests/CsSshClient.Desktop.Tests/CsSshClient.Desktop.Tests.csproj`).
- [ ] Bump `Avalonia.Themes.Fluent` `12.2.1` -> `12.2.2` (`tests/CsSshClient.Desktop.Tests/CsSshClient.Desktop.Tests.csproj`).
- [ ] Bump `Avalonia.Headless` `12.1.6` -> `12.2.2` and `Avalonia.Themes.Fluent` `12.1.6` -> `12.2.2` (`tools/RigProbe/RigProbe.csproj`).
- [ ] Bump `XtermSharp.Net.Avalonia` `[0.2.7]` -> `[0.2.9]` (XtermSharp.Net 0.2.9 tagged/pushed, NuGet ready).
- [ ] Update other compatible dependencies/libraries where possible (record versions changed/skipped).
- [ ] `dotnet restore CsSshClient.slnx`.

## T2 - Version/changelog/verification and evidence

- [ ] Update `Directory.Build.props` version to `0.2.10`.
- [ ] Update `AGENTS.md` current-state/dependency notes.
- [ ] Update `docs/changelog.md` with 0.2.10 entry (tag+commit recorded at release).
- [ ] `dotnet build CsSshClient.slnx -c Debug` passes.
- [ ] Core/Ssh/Desktop tests pass.
- [ ] Record evidence/outcome in spec/plan/todo.

## Release hygiene (when work is executed)

- [ ] Tag final commit with `v0.2.10` after last `Tx` commit and green verification (per workspace AGENTS).