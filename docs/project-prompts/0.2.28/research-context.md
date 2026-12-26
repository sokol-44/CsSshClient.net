# Research context & accepted design - 0.2.28

Source: `evidence/ai-chat-1.md` (user design conversation, 2026-12-26) and visual/UI drafts in
`evidence/inout/` (8 screenshots + 9 `.axaml` drafts based on commit
`d43807e46a1b84e9425e3a269c38657a04ca95ed`). This folder is self-contained: all evidence and
decisions needed for implementation and review are copied here.

Project item: `20261213-1207-ui-desktop-ux-and-presentation-gaps`, narrowed by explicit user
decision to **scope (A): the professional desktop UI/VM redesign** (`0.2.28`).

## 1. Locked user decisions

| # | Decision | Comment/Reason |
|---|---|---|
| D1 | General look & feel must be more professional; current UI looks "unfinished" (pure `#000000` chrome, unstyled default Avalonia controls, spacing/hierarchy, clipped toolbar, inconsistent detail formatting) | Layout structure is sound; polish surfaces, hierarchy, controls, and formatting instead of reinventing navigation. |
| D2 | Skip SCP/SFTP UI rework for now; do the recommended design for everything else | Keep SFTP/SCP panel layout, controls, and bindings unchanged; only swap hardcoded `#1E1E1E`/`#333333` fills to theme-aware brushes. |
| D3 | Light/Dark following system setting + manual `System`/`Light`/`Dark` override; Windows-first | Avalonia `FluentTheme` with `RequestedThemeVariant` and paired `Light`/`Dark` `ThemeDictionaries`. |
| D4 | Terminal viewport, canvas, and resize gutters follow the active theme (D5 = B in `implementation-questions-choices.md`) | `TerminalBackgroundBrush` = `#FFFFFF` (Light) / `#000000` (Dark) on viewport `Border` and `TerminalHost`; sync terminal engine colors for readable text and no mismatched flash. |
| D5 | Built-in fonts only; `term-base` is enough for now (English UI) | Single `AppMonoFont` resource key so a bundled `term-base` `avares://` face can be pinned later without layout churn. |
| D6 | Target users: classic PuTTY / mRemoteNG switchers — speed, density, keyboard-first | Compact controls, filter/search, double-click/`Enter` connect, `Ctrl+F` filter, `Delete` with confirmation, `IsDefault`/`IsCancel`. |
| D7 | Lightweight scope: no docking layouts, no full dual-pane SFTP browsers, no credential vaults | Surface saved profiles, `--no-tabs` vs tabbed workflow, SSH auth prompts, minimal SFTP panel, port forwarding/ProxyJump status, structured connection/security/forwarding snapshots, TOFU known-hosts management, OSC 52 toggles (`AllowOsc52Write`/`AllowOsc52Read`), diagnostics bundle export with opt-in `.dmp` warning. |
| D8 | Analyze current layout from real `.axaml` before rewriting | Preserve every existing `x:Name`, `x:DataType`, binding, command, and event handler from baseline commit `d43807e`. |

Decision note: D4 above implements choice D5 = B from `implementation-questions-choices.md` (user decision, 2026-12-26), which supersedes the `#000000`-in-both-themes terminal constraint recorded in `evidence/ai-chat-1.md` and the `evidence/inout/` drafts.

## 2. Design system (resource keys from `evidence/inout/App.axaml`)

Chat-suggested hex guide vs delivered resource dictionary (the file is authoritative, with
`TerminalBackgroundBrush` overridden for `0.2.28` per choices D5 = B):

| Resource key | Dark | Light |
|---|---|---|
| `AppSurfaceBrush` | `#202022` | `#F5F5F7` |
| `ChromeBackgroundBrush` | `#18181A` | `#ECECEF` |
| `CardBackgroundBrush` | `#27272A` | `#FFFFFF` |
| `ElevatedSurfaceBrush` | `#1D1D20` | `#F2F2F5` |
| `SubtleBorderBrush` | `#35353A` | `#DCDCE1` |
| `StrongBorderBrush` | `#48484F` | `#C6C6CE` |
| `PrimaryTextBrush` / `MutedTextBrush` | `#E6E6EA` / `#9E9EA8` | `#1A1A1E` / `#5F5F69` |
| `AccentBrush` / `LinkHoverBrush` | `#4CA0E0` / `#75B8EB` | `#0067C0` / `#004E94` |
| `TabActiveBackgroundBrush` | `#26262A` | `#FFFFFF` |
| `DangerBannerBackgroundBrush` / `DangerAccentBrush` | `#331B1B` / `#F48771` | `#FDF2F2` / `#C42B1C` |
| `TerminalBackgroundBrush` | `#000000` | `#FFFFFF` (follows active theme, choices D5 = B) |

Other keys and chat-proposed guide values (informational only): Dark `#181818` / `#202020` /
`#262626` / `#333333`; Light `#F3F3F3` / `#FFFFFF` / `#F8F8F8` / `#E5E5E5`.

- `App.axaml`: `RequestedThemeVariant="Default"`, `<FluentTheme />`, paired `Light`/`Dark`
  `ThemeDictionaries`, consumed via `DynamicResource` brushes; `AppMonoFont` =
  `Consolas, Cascadia Mono, DejaVu Sans Mono, Menlo, monospace` (with comment to swap to bundled
  `term-base` `avares://` family).
- Reusable classes in delivered `App.axaml`: `Border.card`, `Border.well`, `Border.footer-bar`,
  `Border.danger-banner`, `Button.chrome-icon`, `Button.icon-subtle`, `Button.link`,
  `Button.status-action`, `TextBlock.section-title`, `TextBlock.field-label`, `TextBlock.danger-text`.
- Icons: replace `⚕`, `🛈`, oversized `+` `Viewbox`, `✕`, `↑`, `↓` glyphs with monochrome
  `PathIcon`/`Path` vectors that adapt to Light/Dark foregrounds; add theme toggle or Settings gear
  next to Info/Diagnostics.
- `App.axaml.cs`: `enum AppThemePreference { System, Light, Dark }` + `ApplyTheme(...)` mapping to
  `ThemeVariant.Default` / `Light` / `Dark` via `Application.Current.RequestedThemeVariant`.

## 3. Screen-by-screen blueprint

1. **Top Tab Bar & Chrome (`MainWindow.axaml`):** compact high-density tabs with 2 px accent
   indicator rather than a heavy blue block; monochrome vector diagnostics icon; theme/Settings gear
   (Light/Dark/System, Known Hosts, `AllowOsc52Write`/`AllowOsc52Read`). Keep the tab strip as the
   **first `Border` child of the root `DockPanel`** so `--no-tabs` (`ApplyTabStripVisibility`)
   continues working; keep `x:Name="TabStripBorder"` from the delivered draft.
2. **New Connection (`QuickConnectView.axaml`):** fixed `240–260 px` saved-sessions sidebar with
   filter/search box (`Ctrl+F` friendly), two-line items (`Session Name` semi-bold + muted
   `user@host:port`), hover actions (`Connect`/`Edit`/`Delete`), double-click and `Enter` to connect.
   Right form `max-width: 600 px`, left-aligned, grouped cards: **Destination** (`Host name or IP`
   star width + labeled `Port` 90 px), **Session Name**, **Authentication** (`Username` max 300 px +
   `Private key file` + `Browse...`), **Terminal Font** (`Font` + labeled `Size` 90 px). Footer
   action bar anchored right/bottom: `Advanced options...` left, `Save Session` secondary +
   `Connect` primary (`IsDefault="True"`) right. Verify `SessionProfile.Host`/`Port` names first.
3. **Connected / Disconnected (`TerminalView.axaml`):** 28 px status bar with subtle divider. Left:
   status dot (green/gray/amber) + `user@host:port` + optional clickable cipher/forwarding badge
   jumping to Diagnostics → Connection. Right: font zoom, `SFTP` (unchanged),
   `Disconnect`/`Reconnect` (hide or swap `Disconnect` when disconnected). Disconnected banner
   becomes compact inline notification with a muted left accent stripe instead of a full-width red
   slab. `Background="{DynamicResource TerminalBackgroundBrush}"` on viewport `Border` and
   `TerminalHost` follows the active theme (`#FFFFFF` Light / `#000000` Dark); sync terminal engine
   colors so cell ink stays readable in both themes.
4. **Advanced Options (`AdvancedOptionsWindow.axaml`):** replace long scroll stack with 3 tabs —
   `Connection` (Compression, Keepalive with `seconds` unit), `Proxy` (Type dropdown enabling/
   disabling Host, Port, User, ProxyJump), `Port forwarding` (header row `Type`, `Local`, `Remote`,
   `Status` + empty state *"No port forwards configured"*). Add global **Privacy / Security**
   section/link for Known Hosts (TOFU) and OSC 52 (`AllowOsc52Write` / `AllowOsc52Read`). Keep
   `ValidationError` visible above the footer on every tab.
5. **Diagnostics (`DiagnosticsWindow.axaml`):** unclipped toolbar (`Export Bundle…`, `Open Folder`
   icon+tooltip), bottom `StatusText`, denser monospace log rows with subtle severity tinting
   (`debug1` neutral, `warn` amber, `error` red), filter box + level filter, export warning stating
   native `.dmp` dumps are **opt-in**, `Connection` tab structured key-value summaries (session
   metadata, negotiated cipher/KEX/MAC, host key fingerprint + TOFU status, ProxyJump hops, active
   forwards) with selectable values. Delivered draft has toolbar, bottom `StatusText`,
   `Name="LogList"`, `Name="ExportBundleButton"`, `Level` ComboBox and selectable
   `ConnectionFields` list — free-text search, severity tinting, and card grouping remain to add.
6. **Host Key (`HostKeyDialog.axaml`):** `SelectableTextBlock` for `FingerprintText`/`PreviousText`;
   `RejectButton` `IsCancel="True"` (fail-closed on `Esc`); `SaveButton` deliberately omits
   `IsDefault="True"`. Keep all 8 `x:Name` controls and `OnReject`/`OnOnce`/`OnSave`.
7. **Secret Prompt (`SecretPromptDialog.axaml`):** `TextWrapping="Wrap"` on `PromptText`, native
   reveal-password button style, `IsDefault`/`IsCancel`.
8. **Information / About (`AboutWindow.axaml`):** `x:Class="CsSshClient.Desktop.Views.AboutWindow"`,
   `x:DataType="vm:AboutViewModel"`, `Background="{DynamicResource AppSurfaceBrush}"`,
   `Title="Information"`. Two theme-aware cards inside a `DockPanel`: top **APPLICATION INFORMATION**
   card (`Fields` two-column `130,*` grid with `SelectableTextBlock` values and
   `Button Classes="link"` for `IsLink` items); bottom **COMPONENTS** card (`264,*` split with
   `Components`/`SelectedComponent` list and header `Open repository` link button plus read-only
   selectable detail `TextBox` on `SelectedComponentDetails` using `AppMonoFont`, no nested
   `ScrollViewer`). Footer `Border.footer-bar` with `Close` (`IsCancel="True"`, `Click="OnClose"`).
   Preserve `OnClose`, `OnLink`, `OnComponentLink`; format `XtermSharp.Net` metadata as
   `Key: Value` rows in `AboutViewModel.cs` instead of raw JSON.

## 4. `x:Name` / handler contract to preserve

| View / File | Required `x:Name` Controls | Wired Handlers / Static Members |
|---|---|---|
| `MainWindow` | *(none; add/keep `TabStripBorder`)* | `ShowTabs`, `DiagnosticsRequested`, `AboutRequested`, `SelectedTab` |
| `QuickConnectView` | *(none required)* | `OnAdvancedOptions`, `OnProfileDoubleTapped`, `OnBrowseKey` |
| `TerminalView` | `TerminalHost` (`Panel`), `SearchBox` (`TextBox`) | `StatusBrushConverter`, `OnMenuCopy`, `OnMenuPaste`, `OnMenuClearScrollback`, `OnSearchBoxKeyDown` |
| `AdvancedOptionsWindow` | *(none required)* | `OnApply`, `OnCancel` |
| `DiagnosticsWindow` | `LogList` (`ListBox`), `ExportBundleButton` (`Button`) | `OnExportBundleClick` (attached in constructor) |
| `HostKeyDialog` | `HeaderText`, `AlgorithmText`, `FingerprintText`, `PreviousText` (`TextBlock`); `WarningBanner` (`Border`); `SaveButton` (`Button`) | `OnReject`, `OnOnce`, `OnSave` |
| `SecretPromptDialog` | `PromptText` (`TextBlock`), `Input` (`TextBox`) | `OnOk`, `OnCancel` |
| `AboutWindow` | *(none required)* | `OnClose`, `OnLink`, `OnComponentLink` |

Delivered drafts use `Name=` (equivalent to `x:Name=` for `FindControl`) in
`DiagnosticsWindow.axaml` and `QuickConnectView.axaml`; keep the same identifiers.

## 5. Code-behind / ViewModel fixes required by this path

- `App.axaml.cs`: `AppThemePreference` / `ApplyTheme`.
- `MainWindow.axaml.cs`: replace `(Content as DockPanel)?.Children.OfType<Border>().FirstOrDefault()`
  with `this.FindControl<Border>("TabStripBorder")` (or bind `IsVisible="{Binding ShowTabs}"`).
- `TerminalView.axaml.cs`: `StatusBrushConverter` reuse static frozen brushes / theme resource keys,
  higher-contrast Light green (`#107C10`) vs Dark green (`#4EC94E`); keep `TerminalHost` on the
  theme-switched `TerminalBackgroundBrush` (and sync terminal engine colors for Light mode);
  unsubscribe lambdas from `bridge.ClipboardWriteRequested` /
  `bridge.ClipboardQueryRequested` in `RebuildControl()`.
- `DiagnosticsWindow.axaml.cs`: `ExportBundleAsync()` inline *"Include native dumps?"* confirmation
  returns `bool?` (`true` include dumps, `false` without, `null` cancel) so clicking `X` aborts
  instead of continuing with `includeNative = false`; honor
  `diag.Config.ExportDefaultIncludeNativeDumps`.
- `HostKeyDialog.axaml.cs`: verify `FindControl<TextBlock>` compiles with `SelectableTextBlock` in
  Avalonia 12; keep `Closing` fail-closed to `HostKeyDecision.Reject`.
- `QuickConnectView.axaml.cs`: `KeyDown` for `Enter` connect, `Ctrl+F` focus filter, `Delete`
  confirm removal.
- `SecretPromptDialog.axaml.cs`: `input.Classes.Add("revealPasswordButton")` only when `isSecret == true`.
- `AboutViewModel.cs`: format `XtermSharp.Net` metadata as `Key: Value` rows instead of raw JSON.
- Verify `SessionProfile.Host` / `Port` property names before applying the sidebar template.

## 6. Draft verification state (from the design conversation)

- Build `dotnet build CsSshClient.slnx -c Debug` (warnings are errors).
- Manual: switch Windows Light/Dark and manual `System`/`Light`/`Dark` override; confirm window
  chrome, forms, status bars, dialogs, terminal canvas, and resize gutters all flip cleanly with
  readable terminal text in both themes.

## 7. Deferred (out of this version)

Owned by other work items or deferred research: Core/Ssh `IConnectionInfoSnapshot` + live forwarded
port state contract; font shaping/ligatures/weight variants and Fixedsys pixel snapping; UIA/
AT-SPI/NSAccessibility and `Terminal.ExportText` screen-reader fallback; visual regression harness
(`20261213-1215`); diagnostics bundle contents/redaction (`20261213-1204`); OSC 52 policy
(`20261213-1202`); forwarding runtime state (`20261213-1205`); OSC 52/known-hosts management policy.
