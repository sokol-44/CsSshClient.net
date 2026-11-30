# Task Log: 0.1.36 — UI Interface Changes & Single-Connection Mode

Spec: `docs/project-prompts/0.1.36-add-ui-interface-changes.md`
Plan: `docs/project-prompts/0.1.36/plan.md`

## T1 — version bump + `--no-tabs` single-connection mode [x]
- [x] `Directory.Build.props`: `Version` 0.1.35 -> 0.1.36
- [x] `CommandLineOptions`: add `bool NoTabs`; `CommandLineParser.TryParse` accepts long-only `--no-tabs` (no short alias); `-S`/`--single` stay exit 2; `Usage` updated; `--` / positional `[user@]host` unchanged
- [x] Core tests: `--no-tabs` parsed, repeated flag idempotent, `-S`/`--single` rejected, no alias, usage string contains flag
- [x] `MainWindowViewModel`: `NoTabs=true` keeps one form (`NewConnectionTabCommand` no-op), `CloseTabAsync` restores a form, manual disconnect raises `ReturnToFormRequested` → form; auto-connect only via `CanAutoConnect`; window close still exits
- [x] `MainWindow.axaml.cs`: tab-strip `Border.IsVisible` follows `ShowTabs` (code-behind keeps shared XAML untouched for T2); existing `App.axaml.cs` `StartupOptions` path reused; `Startup_HasOneQuickConnectTab` semantics preserved
- [x] Desktop tests: no extra tabs, close/disconnect return to form, tab mode unaffected
- Verification: build 0 warnings / 0 errors; focused Core 55/55 + Desktop 9/9 green; full Core 148/148 + Desktop 95/95 + Ssh 144/144 green; Terminal 12 pre-existing failures from missing gitignored fuzz artifacts (recorded in `docs/todo/todo-ui.md`)

## T2 — layout fill + centered glyphs + Information button [x]
- [x] `QuickConnectView.axaml`: root `Grid` `HorizontalAlignment="Stretch" VerticalAlignment="Stretch" Margin="16"`; `MaxWidth` removed; port control 120 / font-size control 80 retained; "Font Size" label retained
- [x] Preserved pre-existing uncommitted edits (`+` FontSize=38, `⚕` FontSize=24, port 120, margin 16); committed with T2
- [x] `MainWindow.axaml`: tab-strip buttons `HorizontalContentAlignment="Center" VerticalContentAlignment="Center"`; added Information button `🛈` (ToolTip "Information / About") bound to new `OpenAboutCommand`; no new keybinding
- [x] `docs/usage.md`: `🛈` = Information/About, `⚕` = Diagnostics, `--no-tabs` documented (CLI block + switches + mode note)
- Verification: build 0 warnings; 741/741 tests green excluding the 12 gitignored fuzz-artifact regressions (full suite 748/760); manual check form fills window with 16px margins and glyphs centered

## T3 — Advanced options popup [x]
- [x] New `AdvancedOptionsWindow` (View) / `AdvancedOptionsViewModel` (VM) / `ForwardRowViewModel`, opened by button placed BEFORE "Font Size"; Cancel / Apply; invalid input blocks Apply atomically
- [x] Fields: Compression combo `none|zlib@openssh.com|zlib` (new-profile default `zlib@openssh.com`; existing profiles keep stored value); KeepAlive checkbox (on => interval, default 15, off => 0); Proxy type/host/port/user + ProxyJump (no password field); forward rows Local/Remote/Dynamic with add/remove via `ForwardSpecParser.TryParse` + `ProxyJumpParser.TryParse`
- [x] Persistence: non-secret `SessionProfile` fields only via `JsonSessionStorage`; `QuickConnectViewModel.BuildProfile()` / saved-session select round-trip; no secrets in `sessions.json` or diagnostics
- [x] Tests: `AdvancedOptionsViewModelTests` (7 cases) — commit round-trip, invalid forward/jump/proxy rejection with no form mutation, keepalive toggle, compression default, forward rows add/remove; `docs/usage.md` documents the dialog
- Verification: build 0 warnings / 0 errors; Desktop 102/102 green; rig proxy/forward scenarios unchanged

## T4 — bundled font choice [x]
- [x] Embedded OFL `.ttf` for Inconsolata, JetBrains Mono, Source Code Pro + full license texts in `src/CsSshClient.Desktop/Fonts/`; `README.md` / `docs/references.md` list upstream commits, OFL 1.1, URLs
- [x] `FontCatalog` (Terminal) uses `SKTypeface.FromStream` with cached `Lazy<SKTypeface?>`, `BundledFonts.Register()` in the composition root; combo options `System default`, `Inconsolata`, `JetBrains Mono`, `Source Code Pro`
- [x] Wire `SessionProfile.FontFamily` -> `QuickConnectViewModel` -> `TerminalViewModel` -> `TerminalControl.FontFamily` -> `RebuildFont()`; system fallback preserved; shared typefaces are never disposed by controls
- [x] Tests: `BundledFontsTests` (3 cases) — real embedded streams resolve + cache, unknown names fall back, profile round-trip, legacy values map to System default; no proprietary font bundled
- Verification: build 0 warnings / 0 errors; Desktop 105/105 green; manual check combo changes terminal glyphs

## T5 — Information/About dialog [x]
- [x] `BeforeTargets="BeforeCompile"` MSBuild target generates gitignored `obj/.../BuildInfo.g.cs` with `Version`, `VersionTag`, `BuildNumber` (CI-overridable), `BuildDate` (UTC ISO); no new NuGet deps; `$(Version)` single source of truth
- [x] New `AboutWindow` / `AboutViewModel` / `AboutField` opened by `🛈` (`ShowAbout` singleton in MainWindow code-behind); fields exactly: app name, short description, author, version tag, build number + date, GitHub URL; unreadable fields omitted (no placeholders)
- [x] GitHub link opens via Avalonia platform launcher (`TopLevel.Launcher.LaunchUriAsync`)
- [x] Tests: `AboutViewModelTests` (3 cases) — generated metadata present, missing fields omitted, number-only build; `docs/usage.md` documents the dialog
- Verification: build 0 warnings / 0 errors; Desktop 108/108 green; manual check all readable fields displayed

## T6 — Diagnostics second tab [ ]
- [ ] `DiagnosticsWindow.axaml`: `TabControl` -> tab 1 "Log" (existing ListBox + toolbar), tab 2 "Connection" read-only key/value list; tab 2 hidden when no terminal tab selected
- [ ] `MainWindowViewModel.OpenDiagnostics` passes `SelectedTab` snapshot to `DiagnosticsViewModel` (code-behind wiring in `MainWindow.axaml.cs`); snapshot reads configured `SessionProfile` fields only (Host, Port, Username, Compression, KeepAliveInterval, ConnectTimeout, AutoReconnect, Ciphers/KexAlgorithms/MACs/HostKeyAlgorithms, Proxy/ProxyHost/ProxyPort/ProxyUser/ProxyJump, forwards, GatewayPorts, ExitOnForwardFailure); no negotiated values, no live ports, no secrets; omit unreadable fields
- [ ] Tests: snapshot has configured fields, excludes secrets/unreadable, tab hidden without terminal; existing 5000-line ring / level tests unchanged
- Verification: build 0 warnings; tests green; manual check two tabs and hidden connection tab without terminal

## Final checkpoint
- [ ] `dotnet build CsSshClient.slnx -c Debug` 0 warnings; `dotnet test CsSshClient.slnx --no-build` green (757 baseline + new tests)
- [ ] Docs synced: `docs/usage.md`, `README.md`, `docs/references.md`, `docs/changelog.md`, `AGENTS.md` Current State, `docs/todo/todo-ui.md`
- [ ] One commit per task: `Milestone 0.1.36 - T[x] <short comment>`, committed immediately on completion
- [ ] `git diff --check` clean; lightweight tag `v0.1.36` on final task commit; changelog records tag
- [ ] Local memory `.serena/memories/0-1-36-ui-changes.md` written
- Verification: spec §8 acceptance criteria met
