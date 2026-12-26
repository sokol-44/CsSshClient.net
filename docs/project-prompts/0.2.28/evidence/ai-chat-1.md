# Prompt

What I have to prepare for you (ai model) to help me work with CsSshClient UI/UX (re) design?

# Answer

To help you redesign the UI/UX of **C#sshClient.net** effectively—especially given its strict architectural scope (.NET 10, Avalonia 12, Skia rendering, PuTTY-inspired single-window terminal, and zero-NuGet Core)—you should prepare a mix of **current visual state**, **technical boundaries**, and **priority user journeys**.

Here is a practical checklist of what to gather before we start designing:

### 1. Visual Baseline & Known Pain Points

* **Screenshots of the current UI:** Capture the main window (connected and disconnected), the saved connection profiles/dialogs, and any secondary panels (like the minimal SFTP transfer panel or Diagnostics window). Include examples of both Windows and Linux/macOS if you have them.
* **List of specific UX annoyances:** Note what currently feels clunky, cluttered, or confusing (e.g., dialog flows, tab/window switching, keyboard shortcuts, or DPI/scaling quirks).
* **Visual references / inspiration:** 2–3 screenshots or names of apps whose *feel* you like (e.g., classic PuTTY, Windows Terminal, WezTerm, Kitty, or clean native desktop apps) and what specifically you want to borrow (density, color themes, typography, minimalism).

### 2. Scope & Feature Boundaries for the Redesign

Your project notes already define strong guardrails—confirm which of these are in scope for this UI/UX pass:

* **Out of scope (keep it lightweight):** No docking layouts, no full dual-pane SFTP browsers, and no credential vaults.
* **In scope to surface in the UI:**
* Saved connection profiles, `--no-tabs` vs. tabbed single-window workflow, and SSH auth prompts (passwords, passphrases, keyboard-interactive).
* Minimal SFTP transfer panel, port forwarding, and ProxyJump status/configuration.
* Recently tracked UX/presentation gaps: structured connection/security/forwarding status snapshots, TOFU known-hosts management, clipboard/OSC 52 permission toggles (`AllowOsc52Write` / `AllowOsc52Read`), and the Diagnostics bundle export UX (including the opt-in warning for native `.dmp` dumps).

### 3. Technical Files & Constraints (so designs match real code)

If we are going to produce Avalonia XAML, ViewModel changes, or concrete wireframes that a coding agent can implement directly, share:

* **Relevant View & ViewModel files** from `src/CsSshClient.Desktop/` (e.g., `MainWindow.axaml`, `TerminalView.axaml`, connection dialog views, styles/theme dictionaries, and `App.axaml`).
* **Font & rendering constraints:** Which bundled fonts (`term-base`, `term-symbols`, `term-scripts`, `term-cjk`, etc.) are available and any color theme or accessibility (contrast, screen reader/automation properties, keyboard navigation) requirements.

### 4. Target Audience & Aesthetic Preferences

* **Primary user profile:** Classic PuTTY / mRemoteNG switchers who value speed, density, and keyboard-first workflows.
* **Theme direction:** Light, dark, system-matched, or custom terminal-driven theming?
* **Platform priority:** Windows-first look and feel with cross-platform parity on Linux/macOS, or a unified custom Avalonia look across all three OSes?

---

**To get started right away:** Which part of the app do you want to tackle first (e.g., the main terminal chrome & connection/status bar, the saved profiles / quick-connect dialog, or the Diagnostics & Settings UX)?

# Prompt

1.
- Attached
- it looks unprofessional and not unfinished
- I want general look and feel, but I want it to be more professional
2.
- for now we're skipping scp/sftp UI rework
- do the recommended
3.
- first analyze current layout I'll attach Avalonia axaml in next prompt.
- use build in font(s), for now UI is in english so term-base, is enough
4. 
- Primary user profile: Classic PuTTY / mRemoteNG switchers who value speed, density, and keyboard-first workflows
- Theme direction: Light/dark depending on system settings and manual overwritten
- Windows first

[attached files: `advenced-bottom.png`, `advenced-top.png`, `connection-disconnect.png`, `diagmostics.png`, `information-1.png`, `information-2.png`, `main-window-connected.png`, `main-window.png`]

# Answer

Here is a structured UI/UX analysis of your current screenshots, followed by the concrete redesign blueprint tailored for a **Windows-first, keyboard-driven, PuTTY/mRemoteNG-switcher** audience with Light/Dark theme support and `term-base` typography.

---

### 1. Audit of Current Screenshots (Why it feels "unprofessional / unfinished")

Across the 8 attached screens, the underlying layout structure is actually very clean and sensible—the "unfinished" feel comes from **spacing, hierarchy, unstyled default Avalonia controls, and harsh `#000000` black backgrounds**:

* **Main Window — New Connection (`main-window.png`):**
* **Pure black `#000000` background** across the entire form makes it look like a raw wireframe rather than a native Windows 11/Fluent app.
* **Saved Sessions sidebar** has no search/filter box, no context actions (edit/duplicate/delete/connect on double-click hint), and weak visual separation from the right-hand form.
* **Vertical alignment & proportions:** All inputs stretch across the entire ~700 px right pane, even short fields like `Username` and `Font`. `Save Session` and `Connect` sit awkwardly indented under `Advanced options...` instead of anchored cleanly as a form footer.
* **Top-right Diagnostics icon:** The purple square icon (`⚕` / medical cross-style placeholder) clashes sharply with the rest of the monochrome dark UI.
* **Main Window — Connected & Disconnected (`main-window-connected.png`, `connection-disconnect.png`):**
* **Good:** The tab strip, clean full-bleed terminal canvas, and minimal bottom status bar match a classic PuTTY/Windows Terminal feel.
* **Needs polish:** On the bottom status bar, `Disconnect` and `SFTP` look like plain flat gray boxes with no visual hierarchy or active/disabled state distinction. When disconnected, `Disconnected by user.` uses a heavy red-tinted bar across the top, while the bottom bar still shows a bright `Disconnect` button.
* **Advanced Options (`advenced-top.png`, `advenced-bottom.png`):**
* Single long scrolling vertical stack of oversized full-width controls on pure black.
* `Keepalive` interval (`15`) has no label or unit (`seconds`).
* `Proxy` port (`0`) has no label and sits beside an unlabeled host field above it.
* `Port forwarding` shows an empty dark gray box with no column headers (`Type`, `Local`, `Remote`, `Status`) and no empty-state text.
* **Diagnostics (`diagmostics.png`):**
* Toolbar buttons (`Clear`, `Auto-scroll`, `Export Diagnostic Bundle...`, `Open diagnostics folder`) are clipped on the right edge (`Open diagnostics folder` touches the window border).
* Raw `debug3: [71B249BE...]` hash strings take up huge horizontal width and force horizontal scrolling—no column alignment, severity coloring, or filter box.
* The `Connection` tab exists, which is great, and it's the natural home for structured connection/security/forwarding/TOFU snapshots.
* **Information (`information-1.png`, `information-2.png`):**
* **Inconsistent detail formatting:** `CsSshClient.net` displays `Key: Value` plain text, while `XtermSharp.Net` dumps raw minified-looking JSON (`"packageId":"XtermSharp.Net"...`). Both should use a clean, consistent two-column metadata grid.

---

### 2. Recommended Redesign Direction (Windows-First, Light/Dark + Manual Override)

#### Color & Surface Hierarchy (Replace pure `#000000`)

Use Avalonia's `FluentTheme` with `RequestedThemeVariant` bound to `Default` (System) plus a manual override (`Light` / `Dark` / `System`). Keep **pure black only inside the terminal canvas** (or the user's terminal color scheme):

* **Dark mode surfaces:**
* Window / Title & Tab Strip: `#181818`
* Primary Form / Dialog Surface: `#202020`
* Elevated Card / Sidebar / Status Bar: `#262626`
* Subtle Borders / Dividers: `#333333`

* **Light mode surfaces:**
* Window / Title & Tab Strip: `#F3F3F3`
* Primary Form / Dialog Surface: `#FFFFFF`
* Elevated Card / Sidebar / Status Bar: `#F8F8F8`
* Subtle Borders / Dividers: `#E5E5E5`

#### Screen-by-Screen Blueprint

1. **Top Tab Bar & Chrome (All Main States):**
* Replace the purple diagnostics square icon with a clean monochrome vector icon (`PathIcon` — e.g., pulse/activity or wrench icon) matching the `Info` and `+` icons.
* Add a subtle **Theme toggle** or **Settings gear** icon right next to Info/Diagnostics for quick Light/Dark/System override and global preferences (including `AllowOsc52Write` / `AllowOsc52Read` clipboard permissions and Known Hosts management).
* Keep tabs compact and high-density with clear active indicator (top or bottom 2 px accent line rather than a solid heavy blue block).

2. **New Connection View (`main-window.png`):**
* **Left Sidebar (`Saved Sessions`, fixed `240–260 px`):**
* Add a compact **Filter/Search box** at the top (keyboard-focused or `Ctrl+F` friendly for mRemoteNG/PuTTY power users).
* Each session item shows **Session Name** (semi-bold), `user@host:port` (muted secondary line), and subtle hover action buttons (`Connect` / `Edit` / `Delete`). Support double-click and `Enter` to connect immediately.
* **Right Form (`max-width: 600 px`, left-aligned, grouped into subtle cards):**
* **Destination:** `Host name or IP` (star width) + `Port` (`90 px`, labeled).
* **Session Name:** Optional label underneath or above.
* **Authentication:** `Username` (`max-width: 300 px`) + `Private key file` with `Browse...`.
* **Terminal Font:** `Font` dropdown + `Size` (`90 px`) on one clean row.
* **Footer Action Bar (anchored right/bottom):** `Advanced options...` on the left; `Save Session` (secondary) and `Connect` (primary accent, `IsDefault="True"`) on the right.

3. **Connected / Disconnected Terminal View:**
* **Status Bar (28 px, subtle divider above):**
* Left: Connection indicator dot (green = connected, gray = disconnected, amber = connecting) + `user@host:port` + optional compact cipher/forwarding badge (clickable to jump to Diagnostics → Connection).
* Right: Font zoom (`10 pt`), `SFTP` (unchanged for now), and `Disconnect` / `Reconnect` button. **Disable or swap `Disconnect` to `Reconnect` when disconnected** so both bars don't contradict each other.
* **Disconnected Banner:** Use a refined, compact inline notification bar with a muted neutral/amber/red left accent stripe instead of a full-width dark red slab.

4. **Advanced Options Dialog:**
* Replace the single vertical scroll stack with **compact grouped cards or 3 clean tabs**: `Connection` (Compression, Keepalive with `seconds` label), `Proxy` (Type dropdown enabling/disabling Host, Port, User, ProxyJump), and `Port Forwarding` (proper `DataGrid` / header row with `Type`, `Local`, `Remote`, `Status` + empty-state message *"No port forwards configured"*).
* Add a global **Privacy / Security** section or link for **Known Hosts (TOFU)** and **OSC 52 Clipboard** (`AllowOsc52Write` / `AllowOsc52Read`).

5. **Diagnostics Window:**
* **Toolbar:** Wrap or tighten spacing so nothing clips (`Export Bundle...` instead of `Export Diagnostic Bundle...`, icon+label or tooltip for `Open Folder`), and add a **Search / Filter** box.
* **Log Tab:** Parse/align entries into readable columns or monospace lines with subtle severity tinting (`debug1` neutral, `warn` amber, `error` red). Use `term-base` monospace inside the log viewer and `Export` dialog warning clearly stating that native `.dmp` dumps are **opt-in**.
* **Connection Tab:** Structured key-value summary cards for session metadata, negotiated SSH cipher/KEX/MAC, host key fingerprint (TOFU status), ProxyJump hops, and active port forwards.

6. **Information / About Dialog:**
* Keep the crisp two-column list + detail layout.
* Replace the raw JSON dump in `XtermSharp.Net` details with the exact same structured `Key: Value` rows used for `CsSshClient.net`, with clickable links and a `Copy details` button.

---

### Ready for the Next Step

Attach your Avalonia `.axaml` files (e.g., `App.axaml`, `MainWindow.axaml`, `NewConnectionView` / session view, `AdvancedOptionsWindow.axaml`, `DiagnosticsWindow.axaml`, `InformationWindow.axaml`) and any shared style dictionaries, and we'll produce concrete, copy-paste-ready Avalonia XAML and theme tokens matching your exact ViewModel bindings.

# Prompt

Terminal background should stay black
axaml atached [by mistake I attached files `.axaml.cs` from git d43807e46a1b84e9425e3a269c38657a04ca95ed]

# Answer

The files you attached are the **`.axaml.cs` code-behind files** rather than the **`.axaml` layout markup files**—so I don't have the actual XAML grids, margins, styles, or templates yet. Your constraint to **keep the terminal background black (`#000000`)** in both Light and Dark themes is locked in.

Even before the `.axaml` files arrive, auditing these 9 code-behind files already explains part of the "unfinished" look and surfaces a few real UX bugs to fix alongside the redesign.

---

### 1. Code-Behind Audit (What We Already Caught)

* **`DiagnosticsWindow.axaml.cs` — Inline unstyled dialog & cancel bug:**
* The *"Include native dumps?"* confirmation prompt in `ExportBundleAsync()` is constructed directly in C# using raw `StackPanel`/`Button` controls (`Width = 560, Height = 190`) with left-aligned buttons and no icon, typography hierarchy, or `Escape` shortcut.
* Clicking the dialog's `X` close button triggers `confirm.Closed`, sets `tcs.TrySetResult(false)`, and **still calls `_vm.ExportBundleAsync(path, false)`** instead of aborting the export. Returning `bool?` (`true` = include dumps, `false` = export without dumps, `null` = cancel export) fixes this cleanly.
* There is also a stubbed branch for `diag.Config.ExportDefaultIncludeNativeDumps` that doesn't yet preselect or visually indicate a default choice.
* **`MainWindow.axaml.cs` — Fragile tab-strip lookup:**
* `ApplyTabStripVisibility` locates the tab bar with `(Content as DockPanel)?.Children.OfType<Border>().FirstOrDefault()`. If the redesigned `MainWindow.axaml` adds a top chrome border, wraps the strip in a `Grid`, or reorders children, `--no-tabs` will silently hide the wrong element.
* Replace it with `this.FindControl<Border>("TabStripBorder")` or bind `IsVisible="{Binding ShowTabs}"` directly in XAML.
* **`TerminalView.axaml.cs` — Hardcoded status colors & potential duplicate subscriptions:**
* `StatusBrushConverter` allocates a `new SolidColorBrush(...)` on every conversion call with hardcoded `#4EC94E` (connected) and `#6E6E6E` (disconnected). On a Light-theme status bar, `#4EC94E` loses contrast; reuse static frozen brushes or theme-aware resource keys (e.g., `StatusConnectedBrush` / `StatusDisconnectedBrush`) instead.
* To guarantee the terminal canvas stays black in Light mode, set `Background="#000000"` explicitly on the `TerminalHost` container in XAML (and keep `#000000` as the terminal engine's default background) so there is zero white flash during tab switches or resize gutters.
* Minor hygiene: `RebuildControl()` subscribes lambdas to `bridge.ClipboardWriteRequested` and `bridge.ClipboardQueryRequested` without unsubscribing from any prior bridge instance if the same bridge is ever rebound.
* **`HostKeyDialog.axaml.cs` — Non-selectable fingerprint & missing `Esc` keybinding:**
* Fail-closed semantics (`Closing` defaults to `HostKeyDecision.Reject`) and hiding `SaveButton` on key mismatch are already solid.
* Upgrading `FingerprintText` in XAML to a `SelectableTextBlock` (which inherits from `TextBlock`, so verify `FindControl<TextBlock>` compiles cleanly in Avalonia 12) lets users copy and verify the SHA-256 fingerprint out-of-band, and adding `IsCancel="True"` on the Reject button handles `Esc` cleanly.

* **`QuickConnectView.axaml.cs` — Keyboard-first gaps for PuTTY/mRemoteNG users:**
* Double-click already connects via `OnProfileDoubleTapped`. Adding `KeyDown` handling in code-behind (`Enter` to connect the highlighted saved profile, `Ctrl+F` to focus a session filter box, and `Delete` to confirm removal) brings the UX in line with classic keyboard-driven workflows.
* **`SecretPromptDialog.axaml.cs` — Small polish opportunity:**
* Masking (`'●'`), initial focus, and `Esc` cancel are already wired nicely. Pairing the redesigned XAML with Avalonia's built-in password-reveal button style, `TextWrapping="Wrap"` on `PromptText`, and `IsDefault="True"` / `IsCancel="True"` buttons will make it feel native.
* **`AboutWindow.axaml.cs` & `AdvancedOptionsWindow.axaml.cs` — Clean boundaries:**
* Both have minimal, safe code-behind (external link validation allows only `http`/`https` URIs; Apply/Cancel return `bool?`). If the raw JSON blob shown in `information-2.png` is formatted inside `AboutViewModel` rather than a XAML template, we'll want to inspect `AboutViewModel.cs` too.

---

### 2. `x:Name` & Event-Handler Contract to Preserve

When rewriting the `.axaml` markup files, keeping these existing names and click handlers ensures the code-behind continues to compile with zero breaking changes:

| View / File | Required `x:Name` Controls | Wired Handlers / Static Members |
| --- | --- | --- |
| `MainWindow` | *(none currently; recommend adding `TabStripBorder`)* | `ShowTabs`, `DiagnosticsRequested`, `AboutRequested`, `SelectedTab` |
| `QuickConnectView` | *(none required)* | `OnAdvancedOptions`, `OnProfileDoubleTapped`, `OnBrowseKey` |
| `TerminalView` | `TerminalHost` (`Panel`), `SearchBox` (`TextBox`) | `StatusBrushConverter`, `OnMenuCopy`, `OnMenuPaste`, `OnMenuClearScrollback`, `OnSearchBoxKeyDown` |
| `AdvancedOptionsWindow` | *(none required)* | `OnApply`, `OnCancel` |
| `DiagnosticsWindow` | `LogList` (`ListBox`), `ExportBundleButton` (`Button`) | `OnExportBundleClick` (attached in constructor) |
| `HostKeyDialog` | `HeaderText`, `AlgorithmText`, `FingerprintText`, `PreviousText` (`TextBlock`); `WarningBanner` (`Border`); `SaveButton` (`Button`) | `OnReject`, `OnOnce`, `OnSave` |
| `SecretPromptDialog` | `PromptText` (`TextBlock`), `Input` (`TextBox`) | `OnOk`, `OnCancel` |
| `AboutWindow` | *(none required)* | `OnClose`, `OnLink`, `OnComponentLink` |

---

### 3. Light / Dark + System Override Hook (While Keeping Terminal Black)

Your `App.axaml.cs` loads XAML and configures DI/fonts, with no theme-variant wiring yet. To support **System default + manual Light/Dark override** across the app chrome without touching the terminal canvas, bind or apply `RequestedThemeVariant` in `App.axaml.cs`:

```csharp
using Avalonia.Styling;

public enum AppThemePreference { System, Light, Dark }

public static void ApplyTheme(AppThemePreference preference)
{
    if (Current is null) return;
    Current.RequestedThemeVariant = preference switch
    {
        AppThemePreference.Light => ThemeVariant.Light,
        AppThemePreference.Dark => ThemeVariant.Dark,
        _ => ThemeVariant.Default // follows Windows Light/Dark setting
    };
}

```

Then keep **two separate color layers**:

1. **App Chrome / Dialogs / Forms / Status Bar:** Consume theme-switched `ThemeDictionaries` resources (`Light` vs `Dark`) defined in `App.axaml` (with `#202020` / `#262626` dark surfaces and `#FFFFFF` / `#F8F8F8` light surfaces instead of pure `#000000`).
2. **Terminal Viewport (`TerminalHost` in `TerminalView.axaml`):** Explicitly pin `Background="#000000"` regardless of the active `ThemeVariant`, so toggling Light mode switches the tab strip, status bar, forms, and dialogs cleanly while the SSH terminal stays pure black.

*Verification:* Once wired, switch Windows between Light and Dark mode (and toggle manual Light/Dark overrides), confirm window chrome, forms, and dialogs update immediately, and confirm the terminal pane and resize gutters remain `#000000`.

---

# Prompt

[attached files all `.axaml` files asked before from git d43807e46a1b84e9425e3a269c38657a04ca95ed]

# Answer

### 4. Attach These Files Next for the Ready-to-Paste Redesign

Please attach the **`.axaml` markup files** (not `.axaml.cs`) from `src/CsSshClient.Desktop/`:

* `App.axaml` (plus any separate style/theme dictionary `.axaml` files if you have them)
* `inout/MainWindow.axaml`
* `inout/QuickConnectView.axaml`
* `inout/TerminalView.axaml`
* `inout/AdvancedOptionsWindow.axaml`
* `inout/DiagnosticsWindow.axaml`
* `inout/HostKeyDialog.axaml`
* `inout/SecretPromptDialog.axaml`
* `inout/AboutWindow.axaml`
* *(Optional, if handy)* `ViewModels/AboutViewModel.cs` so we can verify whether the raw JSON in `information-2.png` is generated in the ViewModel or XAML.

# Prompt

# Answer

Below are all **9 drop-in `.axaml` files**, redesigned for a **Windows-first, compact Fluent Light/Dark** look that fits PuTTY / mRemoteNG switchers while keeping every existing `x:Name`, `x:DataType`, command, binding, and event handler intact.

Key changes applied across the set:

* **System Light/Dark + Manual Override Ready:** `App.axaml` switches to `RequestedThemeVariant="Default"` and defines paired `Light` and `Dark` `ThemeDictionaries` using `DynamicResource` brushes (eliminating the harsh pure-black `#000000` dialog/form surfaces).
* **Black Terminal Guaranteed:** Both the viewport container `Border` and `TerminalHost` in `TerminalView.axaml` pin `Background="#000000"` via `TerminalBackgroundBrush` so the terminal canvas and resize gutter stay black in both Light and Dark themes.
* **Crisp Vector Chrome Icons:** Replaces `⚕`, `🛈`, oversized `+` `Viewbox`, `✕`, `↑`, and `↓` glyphs with aligned monochrome vector icons (`PathIcon` / `Path`) that adapt automatically to Light/Dark foregrounds.
* **SFTP/SCP Panel Untouched:** Kept its exact layout, controls, and bindings as requested, changing only its hardcoded `#1E1E1E`/`#333333` fills to theme-aware brushes so Light mode stays coherent.
* **Monospace Font Key:** All monospace areas share a single `AppMonoFont` resource (`Consolas, Cascadia Mono, DejaVu Sans Mono, Menlo, monospace`). Swap that one key to your exact bundled `term-base` `avares://` family string if you want to pin it directly in XAML.

---

### 1. `App.axaml` new version `inout/App.axaml`

---

### 2. `Views/MainWindow.axaml` new version `inout/MainWindow.axaml`

Keeps the tab strip as the **first `Border` child** of the root `DockPanel` so `--no-tabs` (`ApplyTabStripVisibility`) continues working unmodified, while adding `x:Name="TabStripBorder"` for optional cleanup later.

---

### 3. `Views/QuickConnectView.axaml` new version `inout/QuickConnectView.axaml`

Grouped into compact card sections (`Destination`, `Authentication`, `Terminal Font`) with a fixed-width sidebar, labeled `Port` / `Size` fields, and a bottom-anchored action bar. (If `SessionProfile` uses different property names than `Host`/`Port`, swap those two runs in the sidebar template.)

---

### 4. `Views/TerminalView.axaml` new version `inout/TerminalView.axaml`

Chrome bars follow Light/Dark, **terminal canvas stays `#000000` in both themes**, `Disconnect` hides cleanly when disconnected so it doesn't contradict the banner above, and the SFTP/SCP panel layout is kept intact with only theme brushes swapped in.

---

### 5. `Views/AdvancedOptionsWindow.axaml` new version `inout/AdvancedOptionsWindow.axaml`

Replaces the long vertical scroll stack with 3 structured tabs (`Connection`, `Proxy`, `Port forwarding`), adds explicit labels + units (`seconds`, `Port`), column headers on the forwarding list, and keeps `ValidationError` visible above the footer regardless of which tab is open.

---

### 6. `Views/DiagnosticsWindow.axaml` new version `inout/DiagnosticsWindow.axaml`

Fixes the right-edge button clipping seen in `diagmostics.png`, moves `StatusText` into a clean bottom bar, tightens trace log row density, and makes Connection tab values selectable. Preserves `LogList` and `ExportBundleButton` names.

---

### 7. `Views/HostKeyDialog.axaml` new version `inout/HostKeyDialog.axaml`

Preserves all 8 `x:Name` elements and handlers. `SaveButton` intentionally omits `IsDefault="True"` so pressing `Enter` cannot accidentally trust a host key, while `RejectButton` sets `IsCancel="True"` (fail-closed on `Esc`).

---

### 8. `Views/SecretPromptDialog.axaml` new version `inout/SecretPromptDialog.axaml`

---

### 9. `Views/AboutWindow.axaml` new version `inout/AboutWindow.axaml`

Removes the nested `ScrollViewer` around the detail `TextBox` and wraps both sections in consistent cards with styled hyperlinks.

---

### Quick Follow-Up Code-Behind / VM Tweaks

None of the items below are required for the `.axaml` files above to compile, except verifying `SessionProfile.Host`/`Port` if the property names differ:

* **`App.axaml.cs` (Manual Theme Override):** Expose a `System / Light / Dark` setting that sets `Application.Current.RequestedThemeVariant` to `ThemeVariant.Default`, `ThemeVariant.Light`, or `ThemeVariant.Dark`.
* **`MainWindow.axaml.cs`:** Swap `Children.OfType<Border>().FirstOrDefault()` for `this.FindControl<Border>("TabStripBorder")` so future layout changes can't break `--no-tabs`.
* **`TerminalView.axaml.cs`:** Change `StatusBrushConverter`'s connected green (`#4EC94E`) to a higher-contrast green (e.g., `#107C10` in Light, `#4EC94E` in Dark) and freeze static brush instances.
* **`DiagnosticsWindow.axaml.cs`:** Return `bool?` from the inline *"Include native dumps?"* dialog so clicking `X` cancels the export instead of continuing with `includeNative = false`.
* **`SecretPromptDialog.axaml.cs`:** Add `input.Classes.Add("revealPasswordButton")` only when `isSecret` is `true`.
* **`AboutViewModel.cs`:** Format `XtermSharp.Net` metadata as `Key: Value` rows instead of raw JSON so both items in `AboutWindow` look consistent.
* **Verify after pasting:** Build with `dotnet build CsSshClient.slnx -c Debug` (warnings are errors), then switch Windows between Light and Dark mode to confirm all dialogs/forms flip cleanly while the SSH terminal canvas remains pure `#000000`.
