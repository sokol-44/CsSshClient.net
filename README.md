# C#sshClient.net

**C#sshClient.net** is a lightweight, PuTTY-inspired desktop SSH client for
Windows, Linux, and macOS. Single-window terminal sessions with saved
connection profiles — no docking layouts, SFTP browsers, or credential vaults.

## Reasons

1. Coding agents can bring my idea to life — I can't program in C# or .NET myself.
2. I hope it can serve mRemoteNG users as a C#-based client that's better than
   PuTTY, as discussed in:
   - [mRemoteNG issue #1721](https://github.com/mRemoteNG/mRemoteNG/issues/1721)
   - [mRemoteNG issue #290](https://github.com/mRemoteNG/mRemoteNG/issues/290)

## Technologies

| Area | Technology | Version |
| --- | --- | --- |
| Runtime / SDK | .NET | 10.0 (`net10.0`) |
| UI framework | Avalonia (+ Skia, Fluent theme, Inter font) | 12.1.6 |
| SSH transport | SSH.NET (native OpenSSH + PuTTY .ppk v2/v3 parsing) | 2026.0.1 |
| MVVM | CommunityToolkit.Mvvm | 8.4.2 |
| Dependency injection | Microsoft.Extensions.DependencyInjection | 11.0.0 |
| Terminal engine/control | XtermSharp.Net / XtermSharp.Net.Avalonia (NuGet 0.2.3, repo github.com/sokol-44/XtermSharp.Net) | 0.2.0 |
| Bundled terminal fonts | Inconsolata, JetBrains Mono, Source Code Pro (SIL OFL 1.1), Fixedsys Excelsior (public domain / CC0), embedded in Desktop | upstream snapshots 2026-11-30, FSE 3.01 (2007) |
| Unit tests | xUnit v3 (`xunit.v3.mtp-off`) | 3.2.2 |
| UI tests | Avalonia.Headless.XUnit | 12.1.6 |
| Test platform | Microsoft.NET.Test.Sdk / xunit.runner.visualstudio | 18.12.0 / 4.0.1 |

xUnit is pinned to v3 `3.2.2`: `Avalonia.Headless.XUnit 12.1.6` is compiled
against it and fails with xUnit 4.x.

## Architecture

Strict dependency graph, all arrows toward `Core`
(details: `docs/project-prompts/0.1.0/00-architecture-and-boundaries.md`):

```text
            Desktop  (composition root: DI + MVVM + views)
           /   |   \
        Ssh  Core  Terminal
           \   ^   /
            Core
```

- **Core** — domain records, interfaces (`ISshSession`, `ITerminalBridge`,
  `ISessionStorage`), `JsonSessionStorage`. Zero NuGet dependencies.
- **Ssh** — SSH.NET transport (native OpenSSH + `.ppk` v2/v3 key loading),
  TOFU host-key verification. Never references Avalonia/Skia.
- **Terminal** — XtermSharp engine + Skia-rendered `TerminalControl` (~60 FPS).
  Never references SSH.NET; talks through Core interfaces.
- **Desktop** — Avalonia views/view-models and DI wiring.

Persistence: non-secret profile metadata in `sessions.json`, trusted host keys
in `known_hosts.json`, both under `%APPDATA%/CsSshClient`
(`~/.config/CsSshClient` on Linux/macOS). Passwords and passphrases are
never stored.

## Build & Run

```powershell
dotnet build CsSshClient.slnx -c Debug   # warnings are errors
dotnet test  CsSshClient.slnx --no-build
dotnet run   --project src/CsSshClient.Desktop/CsSshClient.Desktop.csproj
```

Note the solution file is `.slnx` (XML solution format), not `.sln`.

Live-rig acceptance (requires the LAN test server, see `docs/project-prompts/0.1.0/06` §3):

```powershell
dotnet run --project tools/RigProbe            # all 39 scenarios
dotnet run --project tools/RigProbe -- flood   # single scenario filter
```

Coverage-guided fuzzing (0.1.5; SharpFuzz 2.2.0 + libfuzzer-dotnet, see
`docs/project-prompts/0.1.5/fuzz-report.md`):

```powershell
dotnet tool install --global SharpFuzz.CommandLine --version 2.2.0  # one-time
pwsh tools/dev-lib/fuzz-all.ps1 -Seconds 60                 # all 5 enabled targets, PASS/FAIL summary
pwsh tools/dev-lib/fuzz-campaign.ps1 -Target cli -Seconds 180  # single target
pwsh tools/dev-lib/fuzz-repro.ps1 -Target cli -InputFile <artifact>  # replay a finding
```

Only project assemblies are instrumented (Core/Ssh allowlist; terminal fuzz moved to XtermSharp.Net).
The libFuzzer engine auto-downloads to gitignored `tools/.fuzz/`.

## Documentation

- `docs/README.md` — documentation index (structure, purpose, subfolders).
- `docs/usage.md` — user guide: connecting, authentication, saved sessions, data files, troubleshooting, command line, GUI.
- `docs/terminal-compatibility.md` — vttest compatibility sheet (+ `docs/VT100-test.md` template).
- `docs/changelog.md` — version history: what versions contained what changes, with references to the other docs.
- `docs/references.md` — external references & dependencies quick index (+ DeepWiki MCP repo index).
- `docs/development/dev-commands.md` — `dev.ps1` / `just` command line, switches, examples and help.
- `docs/project-prompts/<version>-<slug>.md` — versioned build-prompt specs (moved from `docs/0.1.*.md`; governing sets under `docs/project-prompts/0.1.0/`).
- `AGENTS.md` + `docs/development/` - project rules and dev workflow.



