# 0.2.10 TODO - Avalonia 12.2.2 bump + dependency updates (20260610 follow-up)

Source (primary): `../../../../docs/work-items/20260610-2041-visual-reflow-erase/`.
Plan: `plan.md`.

> Scope: only this version's bounded scope (20260610 Avalonia bump follow-up + compatible dependency/library updates). No unrelated fixes/features. Visual golden harness is moved to 1215 and out of scope.

## T1 - Bump Avalonia, XtermSharp.Net, and other compatible dependencies

- [x] Confirm newest Avalonia 12.2.x on NuGet (2026-12-19 check: `12.2.2`).
- [x] Inventory other NuGet dependencies and identify latest compatible updates.
- [x] Check XtermSharp.Net 0.2.9 companion bump status (completed/tagged/pushed; NuGet ready).
- [x] Bump `Avalonia.Desktop` `12.2.1` -> `12.2.2` (`src/CsSshClient.Desktop/CsSshClient.Desktop.csproj`).
- [x] Bump `Avalonia.Fonts.Inter` `12.2.1` -> `12.2.2`.
- [x] Bump `Avalonia.Themes.Fluent` `12.2.1` -> `12.2.2`.
- [x] Bump `Avalonia.Headless.XUnit` `12.2.1` -> `12.2.2` (`tests/CsSshClient.Desktop.Tests/CsSshClient.Desktop.Tests.csproj`).
- [x] Bump `Avalonia.Themes.Fluent` `12.2.1` -> `12.2.2` (`tests/CsSshClient.Desktop.Tests/CsSshClient.Desktop.Tests.csproj`).
- [x] Bump `Avalonia.Headless` `12.1.6` -> `12.2.2` and `Avalonia.Themes.Fluent` `12.1.6` -> `12.2.2` (`tools/RigProbe/RigProbe.csproj`).
- [x] Bump `XtermSharp.Net.Avalonia` `[0.2.7]` -> `[0.2.9]` (XtermSharp.Net 0.2.9 tagged/pushed, NuGet ready).
- [x] Update other compatible dependencies/libraries where possible (record versions changed/skipped).
  - Updated: `Microsoft.Diagnostics.Runtime` 4.0.722401 -> 4.2.751201, `Microsoft.Extensions.TimeProvider.Testing` 11.0.1 -> 11.1.0, `xunit.runner.visualstudio` 4.0.1 -> 4.0.2 (Core.Tests consistency), `SharpFuzz` 2.2.0 -> 2.3.0.
  - Kept: `SSH.NET` 2026.0.1 (latest), `Microsoft.Extensions.Logging.Abstractions` 8.0.3 (pinned to SSH.NET dep), `Microsoft.Extensions.DependencyInjection` 11.0.1 (latest stable), `CommunityToolkit.Mvvm` 8.4.2 (latest), `BenchmarkDotNet` 0.15.8 (latest), `coverlet.collector` 10.1.1 (latest), `Microsoft.NET.Test.Sdk` 18.13.0 (latest), `xunit.v3.mtp-off` 3.2.2 (compat pin), `Roslynator.Analyzers` 5.0.1 (5.1.0 available but analyzer bump may add warnings under TreatWarningsAsErrors), `Microsoft.VisualStudio.Threading.Analyzers` 17.14.15 (18.13.4 major; may add warnings).
- [x] `dotnet restore CsSshClient.slnx` (PASS).

## T2 - Version/changelog/verification and evidence

- [x] Update `Directory.Build.props` version to `0.2.10`.
- [x] Update `AGENTS.md` current-state/dependency notes.
- [x] Update `docs/changelog.md` with 0.2.10 entry (tag+commit recorded at release).
- [x] `dotnet build CsSshClient.slnx -c Debug` passes (0 warnings, 0 errors).
- [x] Core/Ssh/Desktop tests pass (`dotnet test CsSshClient.slnx -c Debug --no-build`: Core 191 passed, Ssh 152 passed/4 skipped, Desktop 146 passed; total 489 passed, 4 skipped, 0 failed).
- [x] Record evidence/outcome in spec/plan/todo.

## Release hygiene (when work is executed)

- [ ] Tag final commit with `v0.2.10` after last `Tx` commit and green verification (per workspace AGENTS).