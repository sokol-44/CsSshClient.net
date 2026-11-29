# Development environment

Dev-environment, library and tool information for LightSshClient; how to run
development, testing and validation.

- Toolchain: .NET 10 SDK (`net10.0`), xUnit v3 `3.2.2`, Avalonia 12.1.6,
  SSH.NET `2026.0.1`, CommunityToolkit.Mvvm 8.4.2, NStack.Core 0.12.0.
- Gates: `dotnet build LightSshClient.slnx -c Debug` (warnings as errors),
  `dotnet test LightSshClient.slnx --no-build`.
- Dev workflows: `tools/dev.ps1` (+ optional `just` wrapper). Full command line,
  switches, examples and help: [`dev-commands.md`](dev-commands.md); command
  bodies and standalone tools live in `tools/dev-lib/` (0.1.28), including
  `dev.ps1 linux-parity` (Windows → Debian/Fedora setup checklist).
- Linux development: [`dev-linux.md`](dev-linux.md) — Debian 13 / Fedora
  prerequisites, PowerShell 7, `just`, build/test, PerfView alternatives, WSL
  and how to consume the `linux-parity` report (0.1.29). Historical spec:
  `docs/project-prompts/0.1.22-add-dev-commands.md`.
- Testing & validation detail: `docs/project-prompts/0.1.0/06-testing-and-verification.md`.

Companion agent rules: `AGENTS.md`, `.opencode/instructions/`.
