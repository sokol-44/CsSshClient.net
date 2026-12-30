# 0.2.38 Todo - Application icon

## Source work item

- User request (2026-12-30): use `docs/CsSshClient.net.png` (after needed resize) as app/taskbar/left top window icons for CsSshClient.net.
- Repo spec: `docs/project-prompts/0.2.38-app-icon.md`

## Scope (mandatory)

- **This source work item is the only scope of this version (no unrelated fixes/features).**
- CsSshClient.net only. Icon/resource wiring only.

## Tasks

- [x] T1 - Version prompt setup: create `docs/project-prompts/0.2.38-app-icon.md`, `docs/project-prompts/0.2.38/plan.md`, `docs/project-prompts/0.2.38/todo.md`; confirm source asset (`docs/CsSshClient.net.png`, 2048x2048 RGBA).
- [x] T2 - Produce icon assets: generate resized PNG/ICO assets from `docs/CsSshClient.net.png` under `src/CsSshClient.Desktop/Assets/`; record sizes/tool used.
- [x] T3 - Wire Desktop icon: set `ApplicationIcon` in `CsSshClient.Desktop.csproj`; set `Window.Icon` in `MainWindow.axaml` (and other top-level windows if any); ensure resource inclusion is correct.
- [x] T4 - Verification + docs: run build/tests/format/check; manual visual confirmation (window title bar, taskbar, Windows exe icon); update `CHANGELOG.md` and affected docs; record outcomes.

## Verification

- [x] `dotnet build CsSshClient.slnx -c Debug` - PASS (2026-12-30, 0 warnings, 0 errors)
- [x] `dotnet test CsSshClient.slnx --no-build` - PASS (Core 200, Desktop 155, Ssh 153 passed/4 skipped Unix-only, 0 failed)
- [x] `dotnet format CsSshClient.slnx --verify-no-changes --verbosity diagnostic` - PASS (0 files formatted)
- [x] `pwsh -NoProfile -File tools/dev.ps1 check` - PASS (2026-12-30, verdict PASS, exit 0; lint/build/format/analyze/quality-report/test/check-skipped-tests=0)
- [ ] Manual: window title-bar icon visible (left top) - NOT RUNNABLE in headless agent session; requires user visual confirmation on Windows desktop
- [ ] Manual: taskbar icon visible - NOT RUNNABLE in headless agent session; requires user visual confirmation on Windows desktop
- [ ] Manual (Windows): built exe icon visible in Explorer - NOT RUNNABLE in headless agent session; requires user visual confirmation on Windows desktop

## Outcome

- Status: complete (T1-T4 done; tag `v0.2.38` created on final task commit `4e4e81f`).
- Source: user request (2026-12-30), source asset `docs/CsSshClient.net.png` (2048x2048 RGBA).
- T2 assets: `src/CsSshClient.Desktop/Assets/app-icon-256.png` (256x256 PNG) and `src/CsSshClient.Desktop/Assets/app.ico` (multi-size ICO: 16,24,32,48,64,128,256) generated with ImageMagick 7.1.1-22 (`magick ... -resize 256x256` / `-define icon:auto-resize=256,128,64,48,32,24,16`) from workspace-root `docs/CsSshClient.net.png`.
- T3 wiring: `ApplicationIcon` + `AvaloniaResource Include="Assets\**"` in `CsSshClient.Desktop.csproj`; `Icon="/Assets/app-icon-256.png"` on MainWindow/About/AdvancedOptions/Diagnostics/HostKey/SecretPrompt windows.
- Manual GUI verification explicitly unverified (headless agent session); user visual confirmation required.
