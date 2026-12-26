# 0.2.28 verification evidence

## Automated checks

- `dotnet build CsSshClient.slnx -c Debug` -> PASS (0 warnings, 0 errors).
- `dotnet test CsSshClient.slnx -c Debug --no-build` -> PASS.
  - `CsSshClient.Desktop.Tests`: 155 passed, 0 failed, 0 skipped.
  - `CsSshClient.Core.Tests`: 198 passed, 0 failed, 0 skipped.
  - `CsSshClient.Ssh.Tests`: 153 passed, 4 skipped, 0 failed.
- `dotnet format CsSshClient.slnx --verify-no-changes` -> PASS.
- `pwsh -NoProfile -File tools/dev.ps1 check` -> see final run record below.

## Manual UI check

- Windows Light/Dark + manual `System`/`Light`/`Dark` override: not executed in this headless CLI session. Requires manual confirmation on a Windows desktop: confirm chrome/forms/status bars/dialogs/terminal canvas/resize gutters flip cleanly with readable terminal text in both themes.

## Notes

- Desktop tests updated to match the intentional 0.2.28 redesign: tab-strip chrome button metrics/glyph structure (`TabStripGlyphTests`) and Quick Connect font-row layout (`QuickConnectFormTests`); About metadata assertions updated for `Key: Value` formatting (`AboutViewModelTests`).
- D5 = B: terminal viewport follows active theme (`TerminalBackgroundBrush` Light `#FFFFFF`, Dark `#000000`); terminal engine default fg/bg is synchronized via OSC 10/11 on rebuild and theme change.


