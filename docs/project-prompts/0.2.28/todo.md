# 0.2.28 - Professional desktop UI redesign - todo

Source work item: `20261213-1207-ui-desktop-ux-and-presentation-gaps`, narrowed to scope (A) (professional desktop UI/VM redesign) by user decision (2026-12-26).
**This source work item is the only scope of this version (no unrelated fixes/features).**

Mirrors `plan.md`. One commit per `Tx` (`Milestone 0.2.28 - T[X] <short comment>`).

## Phase A - Theme foundation

- [x] **T1** Theme foundation
  - [x] `App.axaml`: `RequestedThemeVariant="Default"`, `<FluentTheme />`, paired `Light`/`Dark` `ThemeDictionaries` using authoritative resource keys from `research-context.md` §2, `DynamicResource` brushes, reusable styles, `AppMonoFont` (swappable to bundled `term-base`).
  - [x] `TerminalBackgroundBrush` = `#FFFFFF` (Light) / `#000000` (Dark) so the terminal follows the active theme; monochrome vector icons replacing `⚕`, `🛈`, oversized `+`, `✕`, `↑`, `↓` glyphs.
  - [x] `App.axaml.cs`: `enum AppThemePreference { System, Light, Dark }` + `ApplyTheme(...)` mapping to `ThemeVariant.Default` / `Light` / `Dark`.
  - [x] SCP/SFTP panel: brush swap only; layout, controls, bindings unchanged.

## Phase B - Views and their code-behind

- [x] **T2** Main chrome and quick connect
  - [x] Verify `SessionProfile.Host` / `Port` property names before applying sidebar template.
  - [x] `MainWindow.axaml`: compact high-density tabs (2 px accent), monochrome vector diagnostics icon, theme/Settings gear (Light/Dark/System, Known Hosts, `AllowOsc52Write`/`AllowOsc52Read`), `TabStripBorder` as first `Border` child of root `DockPanel`.
  - [x] `MainWindow.axaml.cs`: replace positional `Children.OfType<Border>().FirstOrDefault()` with `this.FindControl<Border>("TabStripBorder")` (or XAML `IsVisible="{Binding ShowTabs}"`) so `--no-tabs` stays reliable.
  - [x] `QuickConnectView.axaml`: 240–260 px filterable saved-sessions sidebar, two-line items, hover actions, grouped cards (`Destination`, `Authentication`, `Terminal Font`), labeled `Port`/`Size`, anchored footer (`Connect` `IsDefault="True"`).
  - [x] `QuickConnectView.axaml.cs`: `KeyDown` for `Enter` connect highlighted profile, `Ctrl+F` focus filter, `Delete` confirm removal.
  - [x] Keep `OnAdvancedOptions`, `OnProfileDoubleTapped`, `OnBrowseKey`.

- [x] **T3** Terminal view
  - [x] `TerminalView.axaml`: theme-aware chrome, `TerminalBackgroundBrush` on viewport `Border` and `TerminalHost` following `ThemeVariant` (sync terminal engine colors for readable text in both themes), 28 px status bar with status dot + `user@host:port` + clickable cipher/forwarding badge, compact disconnected banner, `Disconnect` hidden/swapped when disconnected, font zoom + `SFTP`.
  - [x] `TerminalView.axaml.cs`: `StatusBrushConverter` static frozen theme-aware brushes (`#107C10` Light / `#4EC94E` Dark; gray disconnected), unsubscribe `bridge.ClipboardWriteRequested` / `ClipboardQueryRequested` lambdas in `RebuildControl()`.
  - [x] Keep `TerminalHost`, `SearchBox`, `OnMenuCopy`, `OnMenuPaste`, `OnMenuClearScrollback`, `OnSearchBoxKeyDown`.

- [x] **T4** Advanced options
  - [x] Replace long scroll stack with `Connection` (Compression, Keepalive `seconds`), `Proxy` (Type enabling/disabling Host/Port/User/ProxyJump), `Port forwarding` (headers `Type`, `Local`, `Remote`, `Status` + *"No port forwards configured"*) tabs.
  - [x] Add global Privacy/Security section or link for Known Hosts (TOFU) and OSC 52 (`AllowOsc52Write` / `AllowOsc52Read`).
  - [x] Keep `ValidationError` visible above footer on every tab; keep `OnApply`/`OnCancel`.

- [x] **T5** Diagnostics
  - [x] `DiagnosticsWindow.axaml`: unclipped toolbar (`Export Bundle…`, `Open Folder` icon+tooltip), filter/level controls, bottom `StatusText`, denser monospace log with severity tinting (`debug1` neutral, `warn` amber, `error` red), selectable structured `Connection` summary, `.dmp` opt-in warning text.
  - [x] `DiagnosticsWindow.axaml.cs`: `ExportBundleAsync()` inline confirmation returns `bool?` (`true` include dumps, `false` without dumps, `null` cancel) so `X` aborts export; honor `diag.Config.ExportDefaultIncludeNativeDumps`.
  - [x] Keep `LogList`, `ExportBundleButton`, `OnExportBundleClick`.

- [x] **T6** Security, auth and About dialogs
  - [x] `HostKeyDialog.axaml`/`.axaml.cs`: `SelectableTextBlock` for `FingerprintText`/`PreviousText` (verify `FindControl<TextBlock>` in Avalonia 12.2.2), `RejectButton` `IsCancel="True"`, `SaveButton` without `IsDefault="True"`, `Closing` fail-closed to `Reject`; keep all 8 `x:Name` controls and `OnReject`/`OnOnce`/`OnSave`.
  - [x] `SecretPromptDialog.axaml`/`.axaml.cs`: `TextWrapping="Wrap"` on `PromptText`, native reveal-password style, `IsDefault`/`IsCancel`, `revealPasswordButton` class only when `isSecret == true`; keep `PromptText`, `Input`, `OnOk`, `OnCancel`.
  - [x] `AboutWindow.axaml`: theme-aware two-column layout — application info card (`Fields` with `SelectableTextBlock` values and `Button Classes="link"` links), components card (`Components`, `SelectedComponent`, `Open repository` link, read-only selectable detail `TextBox` with `AppMonoFont`, no nested `ScrollViewer`), footer `Close` (`IsCancel="True"`), theme resources (`AppSurfaceBrush`, `CardBackgroundBrush`, `ElevatedSurfaceBrush`, `SubtleBorderBrush`, `ChromeBackgroundBrush`, `AppMonoFont`); keep `OnClose`, `OnLink`, `OnComponentLink`.
  - [x] `AboutViewModel.cs`: format `XtermSharp.Net` metadata as `Key: Value` rows instead of raw JSON.
  - [x] Verify no `x:Name`, `x:DataType`, binding, command, or event handler contract was broken.

## Phase C - Verification and closure

- [x] **T7** Verification evidence
  - [x] `dotnet build CsSshClient.slnx -c Debug`, `dotnet test CsSshClient.slnx -c Debug --no-build`, `dotnet format CsSshClient.slnx --verify-no-changes`, `pwsh -NoProfile -File tools/dev.ps1 check` PASS.
  - [ ] Manual: Windows Light/Dark + manual `System`/`Light`/`Dark` override flips chrome/forms/dialogs, terminal canvas, and resize gutters cleanly with readable terminal text in both themes. (not executed in this headless CLI session; recorded in verification-evidence.md)
  - [x] Record evidence in `docs/project-prompts/0.2.28/verification-evidence.md`.

- [ ] **T8** Docs and release
  - [ ] Update `README.md`, `AGENTS.md` current state, `docs/README.md`.
  - [ ] Update `docs/changelog.md` with the `0.2.28` entry.
  - [ ] Bump `Directory.Build.props` to `0.2.28`.
  - [ ] Tag `v0.2.28` on the last task commit after green verification; record tag + hash in changelog.




