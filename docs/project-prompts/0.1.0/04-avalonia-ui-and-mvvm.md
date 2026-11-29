# 04 — Avalonia UI & MVVM Specification

> **Status update (Milestone 4 complete):** Shipped `ViewModels/` (TabItemViewModel,
> MainWindowViewModel, QuickConnectViewModel, TerminalViewModel), `Views/` (MainWindow,
> QuickConnectView, TerminalView, HostKeyDialog, SecretPromptDialog), `Services/`
> (ISessionFactory/SessionFactory, IDialogService/DialogService), DI composition root in App.axaml.cs.
> Deviations/additions vs this spec: file picker lives in view code-behind (platform service,
> not a VM command); TerminalControl created in TerminalView code-behind (constructor needs the
> bridge instance); Disconnect button in the status bar + Reconnect rebuilds the control via
> `TerminalViewModel.BridgeChanged`; right-click opens a context menu (Copy/Paste/Clear Scrollback)
> unless a selection exists (then PuTTY-style paste); `TerminalBridge.ClearScrollback()` added
> (engine has no such API — trims CircularList in place). Avalonia 12 notes: TextBox.Watermark
> obsolete → PlaceholderText; Window has no DialogResult (track decision field + Closing default);
> Dispatcher.UIThread.InvokeAsync(Func<Task<T>>) already returns Task<T> (no Unwrap);
> Avalonia.Diagnostics has no 12.x release — removed. Tests: tests/LightSshClient.Desktop.Tests
> (22 headless ViewModel tests with fake storage/factory/dialogs).

## 1. Design Philosophy & Scope Guardrails

The UI replicates the immediate, low-friction workflow of **PuTTY** modernized with **Avalonia FluentTheme (Dark Mode)**:
- **Startup State:** Opens directly into a clean window containing a **Quick Connect / Saved Sessions** view (or first tab) with zero splash screens or nested folder trees.
- **Tab Bar:** Supports simple flat tabs (`TabControl` or custom strip) where each tab is either a **New Connection** form or an **Active Terminal Session**.
- **Strict Exclusions:** Do **not** implement docking windows, split panes, collapsible session sidebars, or embedded SFTP file managers.

---

## 2. ViewModels (`src/LightSshClient.Desktop/ViewModels/`)

Use `CommunityToolkit.Mvvm.ComponentModel.ObservableObject` and source generators (`[ObservableProperty]`, `[RelayCommand]`).

### `MainWindowViewModel.cs`
Manages the collection of open tabs and active selection:
- `ObservableCollection<TabItemViewModel> Tabs { get; }`
- `[ObservableProperty] private TabItemViewModel? _selectedTab;`
- `[RelayCommand] private void NewConnectionTab()` — appends a new `QuickConnectViewModel` tab and selects it.
- `[RelayCommand] private async Task CloseTabAsync(TabItemViewModel tab)` — disposes `TerminalViewModel` (closing `ISshSession`) and removes the tab; if no tabs remain, opens a fresh `QuickConnectViewModel`.

### `QuickConnectViewModel.cs`
Binds the PuTTY-style connection form and saved session list:
- **Form Properties:**
  - `[ObservableProperty] private string _sessionName = string.Empty;`
  - `[ObservableProperty] private string _host = string.Empty;`
  - `[ObservableProperty] private int _port = 22;`
  - `[ObservableProperty] private string _username = string.Empty;`
  - `[ObservableProperty] private string? _privateKeyPath;`
  - `[ObservableProperty] private double _fontSize = 14.0;`
  - `[ObservableProperty] private string? _errorMessage;`
  - `[ObservableProperty] private bool _isConnecting;`
- **Saved Sessions List:**
  - `ObservableCollection<SessionProfile> SavedProfiles { get; }` (sorted by `LastUsedUtc` descending).
  - `[ObservableProperty] private SessionProfile? _selectedProfile;` — selecting an item populates the form fields (`Host`, `Port`, `Username`, `PrivateKeyPath`, `FontSize`, `SessionName`).
- **Commands:**
  - `[RelayCommand] private async Task BrowseKeyFileAsync()` — opens Avalonia `IStorageProvider.OpenFilePickerAsync` filtered for `*.ppk`, `*.pem`, `id_*`, and `*.*`.
  - `[RelayCommand] private async Task SaveProfileAsync()` — upserts the current form values into `ISessionStorage`.
  - `[RelayCommand] private async Task DeleteProfileAsync(SessionProfile profile)` — removes profile from `ISessionStorage`.
  - `[RelayCommand] private async Task ConnectAsync()` — validates `Host` and `Username`, updates `LastUsedUtc` if saved, and replaces the current tab's content with an initialized `TerminalViewModel`.

### `TerminalViewModel.cs`
Hosts an active SSH session inside a tab:
- **Properties:**
  - `[ObservableProperty] private string _title = "SSH Session";`
  - `[ObservableProperty] private bool _isConnected;`
  - `[ObservableProperty] private string? _disconnectReason;`
  - `public ITerminalBridge Bridge { get; }`
  - `public TerminalEngine Terminal { get; }` (bound to `TerminalControl`)
- **Interactive Dialog Hooks:**
  - Wires `ISshSession.VerifyHostKeyCallback` to display a modal confirmation dialog (`HostKeyDialog.axaml`) showing the SHA-256 fingerprint and warning banner if `IsKeyMismatch == true`.
  - Wires `ISshSession.PromptSecretCallback` to display a masked password/passphrase dialog (`SecretPromptDialog.axaml`) when key passphrase or keyboard-interactive password auth is requested.
- **Commands:**
  - `[RelayCommand] private void CopySelection()` — copies selected text from `TerminalControl` to `TopLevel.Clipboard`.
  - `[RelayCommand] private async Task PasteClipboardAsync()` — reads text from `TopLevel.Clipboard` and sends UTF-8 bytes via `Bridge.SendUserInput(...)` (wrapping in bracketed paste `\e[200~ ... \e[201~` if enabled in terminal mode).
  - `[RelayCommand] private async Task ReconnectAsync()` — re-establishes `ISshSession` with the same `SessionProfile` when `IsConnected == false`.

---

## 3. Views (`src/LightSshClient.Desktop/Views/`)

### `MainWindow.axaml`
- Window defaults: `Width="1024"`, `Height="680"`, `MinWidth="640"`, `MinHeight="400"`, `Title="{Binding SelectedTab.Title, FallbackValue='LightSshClient'}"`.
- Top strip: Compact tab header bar (`Height="34"`) with `+` button (`NewConnectionTabCommand`) and close (`×`) button per tab.
- Keyboard shortcuts at window level:
  - `Ctrl+Shift+T`: Open new connection tab.
  - `Ctrl+Shift+W`: Close current tab.
  - `Ctrl+Tab` / `Ctrl+Shift+Tab`: Cycle open tabs.

### `QuickConnectView.axaml`
Two-column responsive layout (`MaxWidth="780"`, centered):
- **Left Column (`Width="260"`):** "Saved Sessions" `ListBox` with double-click-to-connect behavior and a `Delete` context menu item.
- **Right Column (`Width="*"`):**
  - Destination group: `Host Name (or IP address)` (`TextBox`, watermark `example.com`) + `Port` (`NumericUpDown`, `Minimum="1"`, `Maximum="65535"`, `Value="22"`).
  - Authentication group: `Username` (`TextBox`) + `Private Key File (.ppk / OpenSSH)` (`TextBox` + `Browse...` button).
  - Appearance group: `Font Size` (`NumericUpDown`, `10` to `28`).
  - Action bar: `Save Session` secondary button + `Connect` primary accent button (`IsDefault="True"` so pressing `Enter` initiates connection).

### `TerminalView.axaml`
- Full-bleed container (`Margin="0"`, `Padding="4"`) with dark background (`#0C0C0C`) hosting `<term:TerminalControl />`.
- Focus management: Automatically calls `TerminalControl.Focus()` when the tab becomes active or connection succeeds.
- Disconnected banner: Non-intrusive top `Border` (`Background="#3A1D1D"`, visible only when `!IsConnected`) displaying `DisconnectReason` and a `Reconnect` button.
- Right-click context menu on `TerminalControl`: `Copy (Ctrl+Shift+C)`, `Paste (Ctrl+Shift+V)`, `Clear Scrollback`.
