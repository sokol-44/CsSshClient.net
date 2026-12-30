# 0.2.38 Plan - Application icon

## Source work item

- User request (2026-12-30): use `docs/CsSshClient.net.png` (after needed resize) as app/taskbar/left top window icons for CsSshClient.net.
- Repo spec: `docs/project-prompts/0.2.38-app-icon.md`
- Source asset: `docs/CsSshClient.net.png` (workspace root; PNG, 2048x2048, RGBA, verified 2026-12-30).

## Scope (mandatory)

- **This source work item is the only scope of this version (no unrelated fixes/features).**
- CsSshClient.net only. No XtermSharp.Net changes.
- Icon/resource wiring only; no unrelated UI/behavior changes.

## Overview

The Desktop app currently has no application/window icon (`MainWindow.axaml` has no `Icon`, `CsSshClient.Desktop.csproj` has no `ApplicationIcon`, and there are no icon assets under `src/CsSshClient.Desktop/`). This version adds a proper icon derived from the existing 2048x2048 source PNG.

## Architecture / risk notes

- Avalonia window icon: `Window.Icon` accepts a `WindowIcon` (bitmap/ICO). Use an avalonia resource path (e.g. `avares://CsSshClient.Desktop/Assets/...`) so it works cross-platform.
- Windows exe/taskbar icon: .NET `ApplicationIcon` expects an `.ico` file. A multi-size ICO (16, 24, 32, 48, 64, 128, 256) gives crisp results for Explorer/taskbar/title bar.
- Keep the master source (`docs/CsSshClient.net.png`) unchanged; commit derived resized assets.
- Asset generation should be reproducible: record the resize command/tool used (ImageMagick `magick`, `dotnet` tool, or Python script) in the version docs/commit message as appropriate. If no tool is available locally, generate with a small checked-in script or document the manual step.
- Risk: transparent PNG edges may look off on dark/light taskbars; verify visually. No design changes in scope unless explicitly requested.

## Phased tasks

- **T1 - Version prompt setup**: create spec/plan/todo (this folder). Confirm source asset and target sizes.
- **T2 - Produce icon assets**: copy/use `docs/CsSshClient.net.png` as source; generate resized PNG(s) and a multi-size `.ico` under `src/CsSshClient.Desktop/Assets/`. Record sizes/command.
- **T3 - Wire Desktop icon**: add `ApplicationIcon` to `CsSshClient.Desktop.csproj`; set `Icon` on `MainWindow` (and any other top-level windows if present). Ensure assets are included as Avalonia resources / content as required.
- **T4 - Verification + docs**: run build/tests/format/check; manual visual confirmation (window title bar, taskbar, exe icon); update `CHANGELOG.md` and any affected docs; record outcomes.

## Verification commands

Run from `CsSshClient.net/`:

```powershell
dotnet build CsSshClient.slnx -c Debug
dotnet test CsSshClient.slnx --no-build
dotnet format CsSshClient.slnx --verify-no-changes --verbosity diagnostic
pwsh -NoProfile -File tools/dev.ps1 check
```

Manual:
- Launch `src/CsSshClient.Desktop` and confirm the icon appears at left-top of the main window and in the taskbar.
- On Windows, confirm the built `CsSshClient.Desktop.exe` shows the icon in Explorer.

## Dependencies / handoff

- Source image: `docs/CsSshClient.net.png` (workspace root).
- No XtermSharp.Net dependency.
- No new NuGet packages expected.

## Outcome / source references

- Status: planned (docs created 2026-12-30). Implementation not started.
- Source: user request (2026-12-30) + `docs/CsSshClient.net.png`.
