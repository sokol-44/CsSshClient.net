# Implementation questions / choices - 0.2.28

Source: `20261213-1207-ui-desktop-ux-and-presentation-gaps` (narrowed to scope A by user decision, 2026-12-26) and `evidence/ai-chat-1.md` (copied into this version folder). Selections marked `[x]` are the recorded decisions.

## D1 - Overall UI direction

- Context: 8 screenshots show a sound layout structure but an "unprofessional / unfinished" look (pure `#000000` chrome, unstyled default Avalonia controls, spacing/hierarchy, clipped toolbar, inconsistent metadata formatting).
- Options:
  - [x] A. Professional Fluent Light/Dark redesign of chrome, forms, status bars and dialogs, preserving layout structure and bindings.
  - [ ] B. Minimal cosmetic tweaks (colors only).
  - [ ] C. New navigation / docking layout.
- Recommendation: A.
- Comment/Reason: User explicitly asked for a more professional general look and feel, then approved the recommended redesign ("do the recommended"); B would not fix hierarchy/clipping, C violates lightweight scope.

## D2 - Version scope (A vs full project backlog)

- Context: `20261213-1207` originally spans Core/Ssh snapshot contracts, font shaping, accessibility APIs, visual regression harness, OSC 52/known-hosts policy, and diagnostics bundle internals; several sub-items have dedicated owners.
- Options:
  - [x] A. This version delivers only the `evidence/ai-chat-1.md` professional desktop UI/VM redesign and its targeted code-behind fixes.
  - [ ] B. Implement the entire `20261213-1207` gaps backlog in one version.
- Recommendation: A (confirmed by user).
- Comment/Reason: Keeps one coherent source work item and one version scope; Core/Ssh snapshot, font shaping, accessibility APIs, visual regression harness, OSC 52/known-hosts policy, and bundle internals stay with their owning items/deferred research.

## D3 - SCP/SFTP UI handling

- Context: user skipped SCP/SFTP UI rework "for now"; Light/Dark theme would otherwise leave its hardcoded `#1E1E1E`/`#333333` fills incoherent.
- Options:
  - [x] A. Keep SCP/SFTP panel layout, controls, and bindings untouched; swap only hardcoded fills to theme-aware brushes.
  - [ ] B. Full SCP/SFTP panel redesign.
- Recommendation: A.
- Comment/Reason: Explicit user decision; preserves working transfer UI while preventing a white-on-white or black-on-black mismatch in Light mode.

## D4 - Theme model and platform priority

- Context: user wants Light/Dark depending on system settings with manual override, Windows first.
- Options:
  - [x] A. `FluentTheme` + `RequestedThemeVariant="Default"` and `AppThemePreference { System, Light, Dark }` manual override via `Application.Current.RequestedThemeVariant`, paired `Light`/`Dark` `ThemeDictionaries`.
  - [ ] B. Custom hand-rolled theme system.
  - [ ] C. Dark-only or Light-only.
- Recommendation: A.
- Comment/Reason: Uses Avalonia's built-in theme switching with minimal code; meets system-follow + manual override and Windows-first Fluent appearance while retaining cross-platform parity.

## D5 - Terminal background guarantee

- Context: replacing pure `#000000` app chrome with a themed Light/Dark surface system; the terminal viewport must stay coherent with the active theme.
- Options:
  - [ ] A. Pin `TerminalBackgroundBrush="#000000"` on the viewport `Border` and `TerminalHost` in both themes, independent of `ThemeVariant`.
  - [x] B. Let the terminal viewport follow the active theme.
- Recommendation: B.
- Comment/Reason: User decision (2026-12-26) supersedes the earlier black-terminal constraint; `TerminalBackgroundBrush` is `#FFFFFF` in Light and `#000000` in Dark, with terminal engine colors synced so text stays readable and tab switches/resizes show no mismatched flash.

## D6 - Typography / bundled fonts

- Context: UI is English only; bundled fonts include `term-base`; font shaping/fallback/weight work is deferred.
- Options:
  - [x] A. Use built-in fonts (`term-base` enough for now) behind one `AppMonoFont` resource key.
  - [ ] B. Implement HarfBuzz shaping, ligatures, Fixedsys pixel snapping, and cross-OS fallback in this version.
- Recommendation: A.
- Comment/Reason: Explicit user decision; single resource key allows pinning the exact `term-base` `avares://` family later without layout changes.

## D7 - Evidence drafts vs final XAML

- Context: `evidence/inout/` contains 9 `.axaml` view baselines from commit `d43807e`; `App.axaml` defines the actual resource keys, and `AboutWindow.axaml` uses theme-aware cards with `SelectableTextBlock` fields, link buttons, and a selectable detail `TextBox`.
- Options:
  - [x] A. Use the 9 `.axaml` view baselines, treat `App.axaml` resource keys as authoritative, preserve the `x:Name`/handler contract, and format `XtermSharp.Net` metadata as `Key: Value` in `AboutViewModel.cs`.
  - [ ] B. Ignore the baselines and redesign all views from scratch.
- Recommendation: A.
- Comment/Reason: Keeps the view baselines coherent with `App.axaml` resource keys and avoids binding churn; `SessionProfile.Host`/`Port` still needs verification before applying the saved-sessions sidebar template.

## D8 - Code-behind / ViewModel fixes in this version

- Context: the chat audit found real UX bugs alongside the XAML work: fragile positional tab-strip lookup, per-conversion brush allocation + Light-theme contrast loss, duplicate clipboard lambda subscriptions, `ExportBundleAsync` continuing after `X` cancel, keyboard-first gaps, and raw JSON in About metadata.
- Options:
  - [x] A. Include these targeted code-behind/VM fixes in `0.2.28` (no new auth/SSH features).
  - [ ] B. Defer all code-behind/VM fixes to a later version.
- Recommendation: A.
- Comment/Reason: These fixes directly support the redesigned XAML (`TabStripBorder`, theme-aware brushes, `IsCancel`/fail-closed, keyboard navigation) and prevent shipped regressions; none expand version scope.
