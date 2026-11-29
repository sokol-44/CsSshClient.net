# LightSshClient

A lightweight, PuTTY-inspired desktop SSH client for Windows, Linux, and macOS.
Single-window terminal sessions with saved connection profiles — no docking
layouts, SFTP browsers, or credential vaults.

## Technologies

| Area | Technology | Version |
| --- | --- | --- |
| Runtime / SDK | .NET | 10.0 (`net10.0`) |
| UI framework | Avalonia (+ Skia, Fluent theme, Inter font) | 12.1.6 |
| Dev tools overlay | Avalonia.Diagnostics | 11.3.23 (latest published) |
| SSH transport | SSH.NET (native OpenSSH + PuTTY .ppk v2/v3 parsing) | 2026.0.1 |
| MVVM | CommunityToolkit.Mvvm | 8.4.2 |
| Dependency injection | Microsoft.Extensions.DependencyInjection | 11.0.0 |
| Terminal engine | XtermSharp (vendored/adapted, Milestone 3) | n/a yet |
| Unit tests | xUnit v3 (`xunit.v3.mtp-off`) | 3.2.2 |
| UI tests | Avalonia.Headless.XUnit | 12.1.6 |
| Test platform | Microsoft.NET.Test.Sdk / xunit.runner.visualstudio | 18.12.0 / 4.0.1 |

xUnit is pinned to v3 `3.2.2`: `Avalonia.Headless.XUnit 12.1.6` is compiled
against it and fails with xUnit 4.x.

## Architecture

Strict dependency graph, all arrows toward `Core`
(details: `docs/00-architecture-and-boundaries.md`):

```text
            Desktop  (composition root: DI + MVVM + views)
           /   |   \
        Ssh  Core  Terminal
           \   ^   /
            Core
```

- **Core** — domain records, interfaces (`ISshSession`, `ITerminalBridge`,
  `ISessionStorage`), `JsonSessionStorage`. Zero NuGet dependencies.
- **Ssh** — SSH.NET transport, `.ppk` key adapter, TOFU host-key verification.
  Never references Avalonia/Skia.
- **Terminal** — XtermSharp engine + Skia-rendered `TerminalControl` (~60 FPS).
  Never references SSH.NET; talks through Core interfaces.
- **Desktop** — Avalonia views/view-models and DI wiring.

Persistence: non-secret profile metadata in `sessions.json`, trusted host keys
in `known_hosts.json`, both under `%APPDATA%/LightSshClient`
(`~/.config/LightSshClient` on Linux/macOS). Passwords and passphrases are
never stored.

## Build & Run

```powershell
dotnet build LightSshClient.slnx -c Debug   # warnings are errors
dotnet test  LightSshClient.slnx --no-build
dotnet run   --project src/LightSshClient.Desktop/LightSshClient.Desktop.csproj
```

Note the solution file is `.slnx` (XML solution format), not `.sln`.

## Project Status

Milestones 1–4 are complete: Core contracts/JSON storage; the SSH layer
(`SshNetSession`, TOFU host-key verification, keyboard-interactive + password
auth, native OpenSSH/`.ppk` key loading — live-verified against a test server);
the terminal layer (vendored XtermSharp engine, KeyMapper, thread-safe
bridge, 60 FPS Skia renderer with selection/clipboard/mouse reporting);
and the desktop UI (PuTTY-style quick-connect form, saved sessions, flat
session tabs, host-key/passphrase dialogs, DI/MVVM composition root).
Integration hardening follows in Milestone 5; see
`docs/05-implementation-roadmap.md` for the plan and gates.

## Documentation

- `docs/00`–`06` — architecture, contracts, SSH/PPK spec, rendering, UI,
  roadmap, and test vectors.
- `AGENTS.md` + `.opencode/instructions/` — rules for AI coding agents.
