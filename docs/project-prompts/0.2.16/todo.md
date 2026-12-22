# TODO - 0.2.16 Upgrade XtermSharp.Net 0.2.19 + font picker + About metadata

Source: `docs/project-prompts/0.2.16-upgrade-xtermsharp-0.2.19-font-picker-about-metadata.md` / `plan.md`.
Scope: this version only (XtermSharp.Net.Avalonia 0.2.19 upgrade + font selection UX Option B + About/Information component metadata). No unrelated fixes/features.

- [x] T1 - Bump `XtermSharp.Net.Avalonia` to `[0.2.19]`; restore/build; fix bump-only compatibility issues. (commit `61b067f`)
- [ ] T2 - Implement font model/validation: universal default (`Universal (based on DejaVu/Noto)`), system font picker source, no local font storage, missing-font `(!)` status, universal `(i)` metadata tooltip, block Connect when selected font is missing/unresolvable.
- [x] T3 - Update Quick Connect UI wiring for font picker + status icon/tooltip; persist selected font name/sentinel only. (commit 1045e37)
- [ ] T4 - Redesign About/Information popup: generic top info + component details/links (CsSshClient.net, XtermSharp packages, SSH.NET, Avalonia, SkiaSharp) using `LibraryInfo` metadata where available.
- [ ] T5 - Add/update tests; run format/build/tests/manual smoke; record results.
- [ ] T6 - Bump version/changelog/docs; final verification; tag `v0.2.16`.

## Evidence

- (pending)
