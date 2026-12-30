# 0.2.38 Todo - Application icon

## Source work item

- User request (2026-12-30): use `docs/CsSshClient.net.png` (after needed resize) as app/taskbar/left top window icons for CsSshClient.net.
- Repo spec: `docs/project-prompts/0.2.38-app-icon.md`

## Scope (mandatory)

- **This source work item is the only scope of this version (no unrelated fixes/features).**
- CsSshClient.net only. Icon/resource wiring only.

## Tasks

- [x] T1 - Version prompt setup: create `docs/project-prompts/0.2.38-app-icon.md`, `docs/project-prompts/0.2.38/plan.md`, `docs/project-prompts/0.2.38/todo.md`; confirm source asset (`docs/CsSshClient.net.png`, 2048x2048 RGBA).
- [ ] T2 - Produce icon assets: generate resized PNG/ICO assets from `docs/CsSshClient.net.png` under `src/CsSshClient.Desktop/Assets/`; record sizes/tool used.
- [ ] T3 - Wire Desktop icon: set `ApplicationIcon` in `CsSshClient.Desktop.csproj`; set `Window.Icon` in `MainWindow.axaml` (and other top-level windows if any); ensure resource inclusion is correct.
- [ ] T4 - Verification + docs: run build/tests/format/check; manual visual confirmation (window title bar, taskbar, Windows exe icon); update `CHANGELOG.md` and affected docs; record outcomes.

## Verification

- [ ] `dotnet build CsSshClient.slnx -c Debug`
- [ ] `dotnet test CsSshClient.slnx --no-build`
- [ ] `dotnet format CsSshClient.slnx --verify-no-changes --verbosity diagnostic`
- [ ] `pwsh -NoProfile -File tools/dev.ps1 check` (if required)
- [ ] Manual: window title-bar icon visible (left top)
- [ ] Manual: taskbar icon visible
- [ ] Manual (Windows): built exe icon visible in Explorer

## Outcome

- Status: planning docs created (2026-12-30). Implementation pending.
- Source: user request (2026-12-30), source asset `docs/CsSshClient.net.png` (2048x2048 RGBA).
