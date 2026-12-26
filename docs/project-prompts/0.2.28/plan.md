# 0.2.28 - Professional desktop UI redesign - plan

## Overview

Professional Windows-first Avalonia Fluent UI/VM redesign for `CsSshClient.net` after the `0.2.17`
release, addressing the "unprofessional / unfinished" desktop look documented in
`evidence/ai-chat-1.md` (8 UI screenshots, `.axaml`/`.axaml.cs` audit at commit `d43807e`, 9
redesigned `.axaml` drafts). Light/Dark follows system settings with a manual override, and the SSH
terminal viewport follows the active theme (decision D5 = B).

Verified baseline facts this plan builds on:

- `Directory.Build.props`: `<Version>0.2.17</Version>`, `TreatWarningsAsErrors=true` with analyzer
  baseline (Roslynator, BannedApiAnalyzers, VS Threading analyzers, Meziantou).
- All 9 `.axaml` and `.axaml.cs` files exist under `src/CsSshClient.Desktop/` with the `x:Name` /
  handler contract recorded in `research-context.md`.
- `evidence/inout/App.axaml` defines the paired `Light`/`Dark` resource dictionary,
  `RequestedThemeVariant="Default"`, `<FluentTheme />`, `AppMonoFont`, and reusable styles; its
  `TerminalBackgroundBrush` is `#000000` in both dictionaries and must be changed for `0.2.28` so
  the terminal surface follows the active theme (`#FFFFFF` Light, `#000000` Dark).
- `evidence/inout/AboutWindow.axaml` defines the About view: `x:Class="CsSshClient.Desktop.Views.AboutWindow"`,
  `x:DataType="vm:AboutViewModel"`, theme-aware two-column cards (`Border.card`, `Border.footer-bar`),
  application `Fields` with `SelectableTextBlock` values and `Button Classes="link"` for links,
  `Components` list with `Open repository` link, selectable detail `TextBox` (`AppMonoFont`),
  footer `Close` (`IsCancel="True"`), no nested `ScrollViewer`; handlers `OnClose`, `OnLink`,
  `OnComponentLink`.
- `AboutViewModel.cs` formats `XtermSharp.Net` component details via `LibraryInfo.Get().ToJson(true)`;
  T6 converts them to `Key: Value` rows.
- `App.axaml.cs` has no theme-variant wiring yet; `MainWindow.axaml.cs` locates the tab strip
  positionally via `(Content as DockPanel)?.Children.OfType<Border>().FirstOrDefault()`.
- `DiagnosticsWindow.axaml.cs` `ExportBundleAsync()` inline confirmation returns `false` on `X`
  close but still calls `_vm.ExportBundleAsync(path, false)` instead of cancelling.

## Source / scope rule

- Source work item: `20261213-1207-ui-desktop-ux-and-presentation-gaps`, narrowed to scope (A)
  (professional desktop UI/VM redesign) by user decision (2026-12-26).
- **This source work item is the only scope of this version (no unrelated fixes/features).**

## Scope

In scope (T1-T8):

1. Theme foundation (`App.axaml` resource dictionaries/styles + `App.axaml.cs` manual override).
2. Nine `.axaml` view redesigns (chrome, quick connect, terminal view, advanced options,
   diagnostics, host key, secret prompt, about) preserving all bindings/handlers.
3. Targeted code-behind / ViewModel fixes required by the redesign.
4. Verification, docs, version bump `0.2.28`, changelog, tag `v0.2.28`.

Out of scope (owned elsewhere / deferred; see `research-context.md` §7):

- Core/Ssh `IConnectionInfoSnapshot` and live forwarded-port state contract.
- Font shaping/ligatures/weight variants, Fixedsys pixel snapping, cross-OS fallback.
- Accessibility APIs (UIA/AT-SPI/NSAccessibility) and `Terminal.ExportText` screen-reader fallback.
- Visual regression harness (`20261213-1215`), diagnostics bundle contents/redaction
  (`20261213-1204`), OSC 52 protocol/policy (`20261213-1202`), forwarding runtime state
  (`20261213-1205`), OSC 52/known-hosts management policy.
- SCP/SFTP UI rework (explicitly skipped; brush swap only).

## Architecture / risk notes

- **Single theme-driven color system (D5 = B):** app chrome/dialogs/forms/status bars and the
  terminal viewport `Border` / `TerminalHost` all consume theme-switched `DynamicResource` brushes
  (`TerminalBackgroundBrush` = `#FFFFFF` Light, `#000000` Dark). Verify in T3 that the external
  terminal engine's background/foreground palette stays synchronized with `ThemeVariant` so cell
  ink is readable in Light mode and no mismatched flash appears on tab switches or resize gutters;
  if the engine cannot follow the theme within this repo's boundary, record the residual explicitly.
- **`--no-tabs` fragility:** `ApplyTabStripVisibility` uses a positional `Border` lookup. Keep the
  tab strip as the first `Border` child of root `DockPanel` and switch to
  `this.FindControl<Border>("TabStripBorder")` (or XAML `IsVisible="{Binding ShowTabs}"`).
- **Status colors:** `StatusBrushConverter` allocates `new SolidColorBrush` per call with hardcoded
  `#4EC94E`/`#6E6E6E`; `#4EC94E` loses contrast on Light status bars. Use static frozen brushes /
  theme resource keys (`#107C10` Light, `#4EC94E` Dark).
- **Clipboard subscriptions:** `RebuildControl()` subscribes lambdas to
  `bridge.ClipboardWriteRequested` and `bridge.ClipboardQueryRequested` without unsubscribing from a
  prior bridge; unsubscribe before rebinding.
- **Host-key fail-closed:** `Closing` defaults to `HostKeyDecision.Reject`; `RejectButton`
  `IsCancel="True"`; `SaveButton` omits `IsDefault="True"` so `Enter` cannot trust a key.
  `SelectableTextBlock` inherits from `TextBlock` — verify `FindControl<TextBlock>` compiles in
  Avalonia 12.2.2.
- **Diagnostics export cancel:** return `bool?` (`true` include dumps, `false` export without dumps,
  `null` cancel) so `X` aborts the export; honor `diag.Config.ExportDefaultIncludeNativeDumps`.
- **Contract verification:** `SessionProfile.Host`/`Port` property names must be checked before
  applying the saved-sessions sidebar template; delivered drafts use `Name=` instead of `x:Name=`
  in `DiagnosticsWindow.axaml` and `QuickConnectView.axaml` (equivalent for `FindControl`).
- **Warnings as errors:** no blanket analyzer suppressions; `dotnet build` fails on warnings.

## Phased tasks / checkpoints

### Phase A - Theme foundation (T1)

- T1: Finalize `App.axaml` paired Light/Dark resource dictionaries, reusable styles, `AppMonoFont`,
  monochrome vector icons, and `App.axaml.cs` `AppThemePreference`/`ApplyTheme` manual override.
- Checkpoint A: system Light/Dark + manual override compile; `TerminalBackgroundBrush` = `#FFFFFF` (Light) / `#000000` (Dark).

### Phase B - Views and their code-behind (T2-T6)

- T2: `MainWindow.axaml` + `MainWindow.axaml.cs` (compact tabs, vector diagnostics icon, theme/
  Settings gear, named `TabStripBorder`); `QuickConnectView.axaml` + `QuickConnectView.axaml.cs`
  (filterable sidebar, grouped cards, anchored footer, `Enter`/`Ctrl+F`/`Delete`).
- T3: `TerminalView.axaml` + `TerminalView.axaml.cs` (theme-aware chrome, terminal canvas follows `ThemeVariant` via `TerminalBackgroundBrush` and synced engine colors,
  28 px status bar, compact disconnected banner, `Disconnect` hidden/swapped when disconnected,
  frozen theme-aware status brushes, clipboard lambda unsubscribe; SFTP/SCP layout untouched).
- T4: `AdvancedOptionsWindow.axaml` (`Connection`/`Proxy`/`Port forwarding` tabs, `seconds` unit,
  forwarding headers + empty state, Privacy/Security link for Known Hosts + OSC 52, `ValidationError`
  above footer).
- T5: `DiagnosticsWindow.axaml` + `DiagnosticsWindow.axaml.cs` (unclipped toolbar + filter, bottom
  `StatusText`, denser severity-tinted log, selectable Connection summary, `.dmp` opt-in warning,
  `bool?` export confirmation).
- T6: `HostKeyDialog.axaml`/`.axaml.cs`, `SecretPromptDialog.axaml`/`.axaml.cs`,
  `AboutWindow.axaml` (theme-aware cards per `research-context.md` §3.8) + `AboutViewModel.cs`
  (`SelectableTextBlock` fingerprint + fail-closed `Esc`, conditional reveal-password class,
  consistent `Key: Value` metadata for both components).
- Checkpoint B: all 9 views compile with unchanged `x:Name`/handler contract; build/test green.

### Phase C - Verification and closure (T7-T8)

- T7: Full verification (commands below) + manual Light/Dark/manual override and terminal-follows-theme
  check; record evidence in `docs/project-prompts/0.2.28/verification-evidence.md`.
- T8: Update `README.md`, `AGENTS.md` current state, `docs/README.md`, `docs/changelog.md`; bump
  `Directory.Build.props` to `0.2.28`; tag `v0.2.28` on the last task commit after green verification.

## Verification commands

From `CsSshClient.net/`:

```powershell
dotnet build CsSshClient.slnx -c Debug
dotnet test CsSshClient.slnx -c Debug --no-build
dotnet format CsSshClient.slnx --verify-no-changes
pwsh -NoProfile -File tools/dev.ps1 check
```

Manual UI check: switch Windows between Light and Dark and exercise `System`/`Light`/`Dark` manual
override; confirm window chrome, forms, status bars, dialogs, terminal canvas, and resize gutters
all flip cleanly with readable terminal text in both themes.

## Dependencies / handoff

- Depends on `0.2.17` baseline (`v0.2.17`).
- Hands deferred items to their owning work items instead of absorbing them: `20261213-1204`
  (diagnostics bundle internals), `20261213-1205` (forwarding runtime state), `20261213-1202`
  (OSC 52 protocol/policy), `20261213-1215` (visual regression harness).
- No `XtermSharp.Net` deliverable in this version.

## Outcome / source references

To be completed during execution: task commit hashes, verification evidence, `v0.2.28` tag.
Source decisions and drafts are copied locally in `research-context.md` and `evidence/`.
