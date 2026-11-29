# LightSshClient — AI Coding Agent Instructions

Lightweight PuTTY-inspired SSH client: .NET 10, Avalonia 12, SkiaSharp, XtermSharp (vendored), SSH.NET.

## Current State
- **Milestone 1 complete**: `Core` implements the domain records, `ISshSession` / `ITerminalBridge` / `ISessionStorage`, and `JsonSessionStorage`. `Ssh` and `Terminal` still have no source files; `Desktop` only has `Program.cs` / `App.axaml` and opens an empty window. `Ssh.Tests` still has the template `UnitTest1`; `Terminal.Tests` has a working Avalonia headless smoke test.
- Follow `docs/05-implementation-roadmap.md` milestones in order; do not scaffold UI before `Core` and `Ssh` compile and pass tests.
- Quick check: `dotnet build LightSshClient.slnx -c Debug` then `dotnet test LightSshClient.slnx --no-build`.

## Detailed Rules (loaded automatically via `opencode.json` `instructions`)
- `.opencode/instructions/build-and-test.md` — commands, toolchain pins, test quirks
- `.opencode/instructions/architecture.md` — project boundaries, scope exclusions, spec index
- `.opencode/instructions/threading.md` — SSH/terminal/UI thread contract
- `.opencode/instructions/documentation.md` — required docs and comment rules
