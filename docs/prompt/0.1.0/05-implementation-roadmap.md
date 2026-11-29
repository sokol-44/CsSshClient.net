markdown
# Implementation Roadmap & Execution Gates

## Execution Protocol for AI Agents
- **Sequential Execution:** Complete milestones strictly in numerical order (`Milestone 1` → `Milestone 6`). Do not scaffold UI views before `Core` and `Ssh` compile and pass unit tests.
- **Verification Gate Rule:** Every milestone ends with a **Definition of Done (DoD)** gate. You MUST run the specified CLI verification commands and confirm zero build errors and zero test failures before advancing to the next milestone.
- **Scope Discipline:** Never add mRemoteNG-style features (folder trees, docking panels, SFTP browsers, encrypted credential databases) even if they seem helpful.

---

## Milestone 1: Solution Scaffolding & Core Contracts
**Goal:** Establish the multi-project `.NET` solution structure, shared build properties, domain models, interfaces, and JSON persistence.

### Tasks
1. Create `Directory.Build.props` at the solution root enforcing `<TargetFramework>net10.0</TargetFramework>`, `<Nullable>enable</Nullable>`, `<ImplicitUsings>enable</ImplicitUsings>`, and `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`.
2. Create the solution `LightSshClient.slnx` and four source projects (`Core`, `Ssh`, `Terminal`, `Desktop`) plus two test projects (`Ssh.Tests`, `Terminal.Tests`) matching `docs/prompt/0.1.0/00-architecture-and-boundaries.md`.
3. Implement all models, interfaces, and `JsonSessionStorage` in `LightSshClient.Core` according to `docs/prompt/0.1.0/01-core-contracts.md`. Ensure `LightSshClient.Core.csproj` has **zero** external `<PackageReference>` entries.

### Definition of Done (Gate 1)
- [x] `dotnet build LightSshClient.slnx` succeeds with 0 warnings and 0 errors.
- [x] `LightSshClient.Core.csproj` contains zero NuGet package references.
- [x] `JsonSessionStorage` correctly serializes/deserializes `SessionProfile` and `HostFingerprint` collections to `%APPDATA%/LightSshClient` (or `~/.config/LightSshClient` on Linux/macOS).

---

## Milestone 2: SSH.NET Integration & Authentication
**Goal:** Implement the networking layer, background stream reader, host key verification, and authentication in `LightSshClient.Ssh`.

### Tasks
1. Add `SSH.NET` (`>= 2024.2.0`) to `LightSshClient.Ssh.csproj`.
2. ~~Implement `PpkKeyAdapter.cs`~~ **Superseded:** SSH.NET `2026.0.1` parses PuTTY `.ppk` v2/v3 natively (incl. Argon2 KDF); `SshNetSession` loads keys directly via `PrivateKeyFile`. A custom adapter was prototyped and stashed under `stash/ppk-adapter/` (reference only).
3. Implement `KnownHostsVerifier.cs` using Trust On First Use (TOFU) persisted via `ISessionStorage`.
4. Implement `SshNetSession.cs` wrapping `SshClient` and `ShellStream` (`xterm-256color`, initial `80x24`), running a background read loop using pooled buffers (`ArrayPool<byte>`) and exposing `DataReceived` and `ResizeTerminal`.
5. Authentication: keyboard-interactive prompts via `ISshSession.PromptSecretCallback` (`AuthenticationPromptBridge`) plus lazy password auth (`PromptPasswordAuthenticationMethod`) for servers offering only `publickey,password`. Verified live (password login + TOFU persistence + silent second connect).

### Definition of Done (Gate 2)
- [x] `dotnet build src/LightSshClient.Ssh/LightSshClient.Ssh.csproj` succeeds with 0 warnings.
- [x] `Ssh.csproj` has zero references to `Avalonia` or `SkiaSharp`.
- [x] Unit tests in `LightSshClient.Ssh.Tests` pass for key loading (OpenSSH + native `.ppk` v3 vector) and `KnownHostsVerifier` (see `docs/prompt/0.1.0/06-testing-and-verification.md`).

---

## Milestone 3: XtermSharp Engine & SkiaSharp Renderer
**Goal:** Integrate the `XtermSharp` terminal emulator core, build the 60 FPS SkiaSharp custom draw control, and implement keyboard-to-VT100 translation.

### Tasks
1. Add `Avalonia` and `Avalonia.Skia` to `LightSshClient.Terminal.csproj`.
2. Vendor or reference the adapted `XtermSharp` engine under `src/LightSshClient.Terminal/XtermEngine/`.
3. Implement `KeyMapper.cs` translating Avalonia `KeyEventArgs` (including `Ctrl`, `Alt`, `Shift`, `F1–F12`, navigation keys, and `ApplicationCursorKeys` mode) to standard VT100/Xterm byte sequences (see `docs/prompt/0.1.0/03-terminal-and-skia-rendering.md`).
4. Implement `TerminalControl.cs` using `ICustomDrawOperation` (`SKCanvas`) with a 16ms (~60 FPS) dirty-flag invalidation timer, monospace font glyph metric calculation, DPI scaling, scrollback viewport, and mouse text selection.
5. Implement `TerminalBridge.cs` connecting `ISshSession.DataReceived` (thread-safe buffer feed) and `TerminalControl` user input (`ISshSession.SendAsync`).

### Definition of Done (Gate 3)
- [x] `dotnet build src/LightSshClient.Terminal/LightSshClient.Terminal.csproj` succeeds with 0 warnings.
- [x] `Terminal.csproj` has zero references to `SSH.NET`.
- [x] Unit tests in `LightSshClient.Terminal.Tests` pass for all `KeyMapper` sequences and terminal resize calculations.

---

## Milestone 4: Avalonia Desktop UI & MVVM Wiring
**Goal:** Build the PuTTY-style `QuickConnectView`, `TerminalView`, and `MainWindow` with dependency injection.

### Tasks
1. Add `Avalonia.Desktop`, `Avalonia.Themes.Fluent`, `CommunityToolkit.Mvvm`, and `Microsoft.Extensions.DependencyInjection` to `LightSshClient.Desktop.csproj`.
2. Configure DI container in `Program.cs` / `App.axaml.cs`.
3. Implement `QuickConnectViewModel` and `QuickConnectView.axaml` (Host, Port, Username, Private Key file picker, Font Size, Saved Sessions list with Load/Save/Delete, and Connect button) following `docs/prompt/0.1.0/04-avalonia-ui-and-mvvm.md`.
4. Implement `TerminalViewModel` and `TerminalView.axaml` hosting `TerminalControl`, connection status bar, clipboard Copy/Paste actions (`Ctrl+Shift+C` / `Ctrl+Shift+V`), and Disconnect button.
5. Wire `MainWindowViewModel` to switch cleanly between `QuickConnectView` and active `TerminalView` sessions (supporting simple top-level session tabs).

### Definition of Done (Gate 4)
- [x] `dotnet build LightSshClient.slnx -c Release` succeeds with 0 warnings and 0 errors.
- [x] `dotnet test LightSshClient.slnx --no-build` passes 100% of unit tests (105: 19 Ssh + 64 Terminal + 22 Desktop).
- [x] Application launches cleanly without unhandled exceptions on startup (Release exe verified).

---

## Milestone 5: Integration Hardening & Stress Verification
**Goal:** Validate real-world SSH terminal compatibility, TUI rendering, and high-throughput stream stability.

### Tasks
1. Verify interactive password/keyboard-interactive authentication prompts inside `TerminalControl`.
2. Verify window resize (`SIGWINCH`) propagation when resizing `MainWindow`.
3. Run the manual/automated stress checklist in `docs/prompt/0.1.0/06-testing-and-verification.md` (`htop`, `vim`, `tmux`, `yes` flood test, `Ctrl+C` interrupt).
4. Fix any rendering artifacts, race conditions, or memory allocations identified during stress testing.

### Definition of Done (Gate 5)
- [x] All acceptance criteria in `docs/prompt/0.1.0/06-testing-and-verification.md` are marked verified (RigProbe 16/16 PASS live; keyboard-interactive unavailable on rig — covered by unit tests).
- [x] Zero UI freezes during sustained `cat` / `yes` output streams (terminal-lock max wait 5–30 ms after sliced-feed fix; Ctrl+C 0–37 ms; 122 unit tests pass).