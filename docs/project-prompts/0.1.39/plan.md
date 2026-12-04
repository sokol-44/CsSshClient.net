# Implementation Plan: 0.1.39 — Fixedsys Excelsior font + Quick Connect form fixes

Source spec: `docs/project-prompts/0.1.39-add-fixedsys-font-and-quickconnect-fixes.md`

## Overview

Bundle the Fixedsys Excelsior 3.01 terminal face as a fourth embedded font, drop the
"System default" combo entry, and finish the Quick Connect form / tab-strip fixes the
user hand-edited (uncommitted). The form must show real defaults (Port 22, FontSize 14,
FontFamily Inconsolata) at startup, backfill defaults when a saved profile has missing
values, keep cleared numeric fields null without throwing `InvalidCastException`, and
report missing/invalid arguments only when the user presses Connect/Save.

## Research results (gate 0)

| Question | Answer | Source |
|---|---|---|
| Why does the ComboBox not fill its `*` grid column? | Fluent theme sets `ComboBox.HorizontalAlignment` to `Left` (not `Stretch`); the control measures to content, so a hard `Width="250"` was the only way it looked wide. `PlaceholderText` widened the measured content, which is why it looked "full width" only with a placeholder. | DeepWiki `AvaloniaUI/Avalonia` (ComboBox theme + template) |
| `NumericUpDown.Value` type | `decimal?` (`Nullable<decimal>`); clearing the text sets it to `null`. Binding a nullable target to a non-nullable `int`/`double` source is the `System.InvalidCastException` the user sees. | Context7 `/websites/api-docs_avaloniaui_net` (`P_Avalonia_Controls_NumericUpDown_Value`) |
| `DataValidationErrors` | Populated from binding validation errors; a `BindingNotification` marked as error sets `HasErrors`. Deferring validation to an explicit command avoids any red state before Connect. | DeepWiki `AvaloniaUI/Avalonia` (ComboBox/`DataValidationErrors` tests) |
| Fixedsys Excelsior 3.01 license | Public domain; where PD is not recognised, CC0 dedication. Original author Darien Valentine; upstream statement in `github.com/kika/fixedsys` README §"Distribution terms"; defunct site FAQ states "Fixedsys Excelsior is free". Bundling permitted with attribution. | webfetch `raw.githubusercontent.com/kika/fixedsys/master/README.md` + Wayback capture of `fixedsysexcelsior.com/information/faq.htm` |
| Local `FSEX301.ttf` identity | nameID 1 = `Fixedsys Excelsior 3.01`, nameID 3 = `DarienValentine: Fixedsys Excelsior 3.01: 2007`, nameID 5 = `Version 3.010 2007`; SHA256 `6EE0F3573BC5E33E93B616EF6282F49BC0E227A31AA753AC76ED2E3F3D02056D`; 575,668 B | TTF `name` table parse |

## Architecture decisions

- **Font catalog stays the single registry.** `FontCatalog.BundledFamilies` becomes the
  combo's `ItemsSource` and the only set of selectable names. Unknown/legacy values are
  normalized to `Inconsolata` in the form; `TerminalControl`'s hardcoded system chain
  remains the last-resort renderer fallback only.
- **Form values are nullable, persisted values are not.** `QuickConnectViewModel.Port`
  becomes `int?` and `FontSize` `double?` so `NumericUpDown` round-trips `null`; validation
  runs only in `ConnectAsync`/`SaveProfileAsync` and converts to the non-nullable
  `SessionProfile` fields.
- **Defaults are applied at the form boundary.** A single helper normalizes each loaded
  profile value; the persisted `SessionProfile` is never rewritten while loading.
- **Combo sizing is fixed in XAML.** `HorizontalAlignment="Stretch"`, no `Width="250"`,
  no `PlaceholderText`; `ItemsSource` bound to a VM list initialized before any selection
  is applied.
- **License text ships with the asset** (`Fonts/licenses/FixedsysExcelsior-PD-CC0.txt`)
  mirroring the 0.1.36 pattern for the OFL faces.

## Task list

### Phase 1: Reproduction + assets
- [x] T1 Version bump `0.1.39`, failing headless `QuickConnectFormTests`
- [x] T2 Fixedsys Excelsior asset + license + docs row
- [x] T3 Font catalog: drop `System default`, add Fixedsys Excelsior

### Checkpoint: assets
- [x] Build 0 warnings; new family resolves; tests red for the documented reasons only

### Phase 2: Form behavior
- [x] T4 Defaults visible at startup (root cause was the combo placeholder/width, not the bindings)
- [x] T5 Saved-profile selection backfills defaults
- [x] T6 Nullable numeric fields + deferred validation
- [x] T7 ComboBox fills its column without `PlaceholderText`

### Checkpoint: form
- [x] Startup shows 22/14/Inconsolata; cleared numerics show an error only on Connect

### Phase 3: Polish
- [x] T8 Tab-strip "+" placement cleanup (+ explicit light foreground; glyph was invisible)
- [x] T9 Docs, changelog, tag `v0.1.39`

### Checkpoint: complete
- [x] Full suite green (excluding 12 pre-existing fuzz-artifact cases), tag created
- [ ] Human visual check of the running app (user)

## Risks and mitigations

| Risk | Impact | Mitigation |
|---|---|---|
| Headless harness cannot observe ComboBox width | Med | Assert `Bounds.Width` after `Measure/Arrange` at 675×640; if unreliable, fall back to asserting `HorizontalAlignment == Stretch` and record the limitation |
| `NumericUpDown` null round-trip still throws in some theme path | Med | Regression test sets `Text = ""` and reads `Value`; VM setters accept `null` by construction |
| Fixedsys Excelsior only looks correct at 16 px | Low | Documented in `docs/usage.md`; no size snapping (non-goal) |
| Existing tests assume `Port` is `int` | Low | T6 updates `QuickConnectViewModelTests`, `ViewModelUnhappyPathTests`, `CliStartupTests` in the same commit |
| User's uncommitted `.axaml` edits are overwritten | High | Keep the user's `Viewbox` approach; only fix indentation and the combo/width attributes |

## Open questions

None — all decisions were answered by the user before the spec was written; remaining
ambiguities resolve to the recommended action.
