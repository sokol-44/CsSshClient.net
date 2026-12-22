# TODO - 0.2.16 Upgrade XtermSharp.Net 0.2.19 + font picker + About metadata

Source: `docs/project-prompts/0.2.16-upgrade-xtermsharp-0.2.19-font-picker-about-metadata.md` / `plan.md`.
Scope: this version only (XtermSharp.Net.Avalonia 0.2.19 upgrade + font selection UX Option B + About/Information component metadata). No unrelated fixes/features.

- [x] T1 - Bump `XtermSharp.Net.Avalonia` to `[0.2.19]`; restore/build; fix bump-only compatibility issues. (commit `61b067f`)
- [x] T2 - Implement font model/validation: universal default (`Universal (based on DejaVu/Noto)`), system font picker source, no local font storage, missing-font `(!)` status, universal `(i)` metadata tooltip, block Connect when selected font is missing/unresolvable. (commit `545fb1f`)
- [x] T3 - Update Quick Connect UI wiring for font picker + status icon/tooltip; persist selected font name/sentinel only. (commit `1045e37`)
- [x] T4 - Redesign About/Information popup: generic top info + component details/links (CsSshClient.net, XtermSharp packages, SSH.NET, Avalonia, SkiaSharp) using `LibraryInfo` metadata where available. (commit `61fa0f1`)
- [x] T5 - Add/update tests; run format/build/tests/manual smoke; record results. (commit `a65eda7`)
- [x] T6 - Bump version/changelog/docs; final verification; tag `v0.2.16`. (commit `ddfc18e`)

## Evidence

- `dotnet format CsSshClient.slnx --verify-no-changes` PASS (after format fix).
- `dotnet build CsSshClient.slnx -c Debug` PASS (0 warnings, 0 errors).
- `dotnet test CsSshClient.slnx -c Debug --no-build` PASS (Core 194 passed, Ssh 152 passed/4 skipped, Desktop 146 passed/0 failed).
- Manual smoke: not run in this headless session (font picker/About UI changes) — needs manual confirmation on Windows desktop.
