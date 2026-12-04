# 0.1.39 todo

Spec: `docs/project-prompts/0.1.39-add-fixedsys-font-and-quickconnect-fixes.md`
Plan: `docs/project-prompts/0.1.39/plan.md`

## Research gate (done)
- [x] DeepWiki `AvaloniaUI/Avalonia`: Fluent ComboBox is `HorizontalAlignment=Left`; placeholder widens measured content
- [x] Context7 api-docs: `NumericUpDown.Value` is `decimal?`
- [x] FSE 3.01 license: public domain / CC0, author Darien Valentine, upstream `github.com/kika/fixedsys`
- [x] Local `FSEX301.ttf` name table verified (`Fixedsys Excelsior 3.01`, v3.010 2007)

## T1 — Version bump + failing repro tests
- [x] `Directory.Build.props` `0.1.38` -> `0.1.39`
- [x] `tests/CsSshClient.Desktop.Tests/QuickConnectFormTests.cs` (headless): defaults visible, combo stretch, cleared numerics, no eager error, profile backfill
- [x] Repro tests fail for the documented reason; build 0 warnings
  - Startup defaults already render headlessly (22/14/Inconsolata) -> the user-visible symptom was the combo placeholder/width hiding the selection
  - Failing: `FontCombo_FillsStarColumn` (theme alignment = Left, placeholder set), `ClearedNumerics_StayNull_UntilConnect` (VM keeps 22), `SelectedProfile_BackfillsMissingValues` (Port 0 copied verbatim)
- [x] Commit `Milestone 0.1.39 - T1 ...`

## T2 — Fixedsys Excelsior asset + license
- [x] `Fonts/licenses/FixedsysExcelsior-PD-CC0.txt`
- [x] `EmbeddedResource` entry `Fonts/FSEX301.ttf` -> `Fonts.FSEX301.ttf`
- [x] `BundledFonts.Entries` += `("Fixedsys Excelsior", "Fonts.FSEX301.ttf")`
- [x] `BundledFontsTests` resolves the new family (cached instance) + `FamilyName` sanity
- [x] `README.md` + `docs/references.md` font rows
- [x] Commit `Milestone 0.1.39 - T2 ...`

## T3 — Catalog + combo: drop "System default"
- [x] `FontCatalog.BundledFamilies` = 4 bundled faces
- [x] `NormalizeFontFamily` unknown/empty -> `Inconsolata`; `BuildProfile` drops the legacy mapping
- [x] `BundledFontsTests` updated; headless glyph regression for the new face
- [x] Commit `Milestone 0.1.39 - T3 ...`

## T4 — Defaults visible at startup
- [x] Root-cause fix for selection/binding order
  - Finding: startup defaults already render (`Value` 22/14, `Text` "22"/"14", `SelectionBoxItem` "Inconsolata"); the user-visible "empty" form came from the combo `PlaceholderText`/fixed width and legacy family normalization, fixed in T3/T7. No product change needed here.
- [x] Startup asserts Port 22 / FontSize 14 / Inconsolata, `ErrorMessage` null
- [x] No validation on construction/field change/profile selection
- [x] Commit `Milestone 0.1.39 - T4 ...`

## T5 — Saved-profile selection backfills defaults
- [x] `ApplyFormDefaults` helper (Port 1-65535, FontSize 10-28, family, compression, keepalive)
- [x] Storage never mutated while loading
- [x] Tests: sparse profile -> defaults; full profile unchanged
- [x] Commit `Milestone 0.1.39 - T5 ...`

## T6 — Nullable numerics + deferred validation
- [x] `Port` -> `int?`, `FontSize` -> `double?`
- [x] Connect/Save messages for null and out-of-range values
- [x] `MainWindowViewModel.ApplyStartupOptions`, `CliStartupTests`, existing VM tests updated
- [x] Commit `Milestone 0.1.39 - T6 ...`

## T7 — ComboBox fills its column
- [x] Remove `Width="250"` + `PlaceholderText`; `HorizontalAlignment="Stretch"`
- [x] Headless width assertion green (255/263 px = column minus 8 px margin)
- [x] Commit `Milestone 0.1.39 - T7 ...`

## T8 — Tab-strip "+" placement
- [x] Keep `Viewbox`+`TextBlock` approach; fix indentation/close tag
- [x] Finding (pixel test): the "+" was not just off-centre, it was nearly invisible - the
      tab-strip buttons inherited the light theme's near-black `Foreground` on the dark
      `#252526` strip. Fixed with explicit `Foreground="#D4D4D4"` on the three strip buttons
      (same value the tab headers use). Layout/commands unchanged.
- [x] Headless pixel measurement at 1.0 and 1.5 render scaling (`TabStripGlyphTests`):
      ink inside the 34x34 button, centre within 3 DIP, artifacts in `tools/.rig/render/tabstrip-*.png`
- [ ] Human visual check of the running app at 100%/150% DPI (user step; headless Skia frame is the gate)
- [x] Commit `Milestone 0.1.39 - T8 ...`

## T9 — Docs + release tag
- [x] `docs/usage.md`, `docs/todo/todo-ui.md`, `README.md`, `docs/references.md`, `docs/changelog.md`, `AGENTS.md`
- [x] Tag `v0.1.39` on the final task commit
- [x] Commit `Milestone 0.1.39 - T9 ...`

## Open item (user)
- [ ] Human visual check of the running app: tab-strip "+" at 100%/150% DPI, Fixedsys Excelsior
      selected in the font combo, cleared Port/Font size error text. Headless artifacts:
      `tools/.rig/render/tabstrip-1.0.png`, `tabstrip-1.5.png`.
