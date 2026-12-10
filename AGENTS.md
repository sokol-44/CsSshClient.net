# C#sshClient.net

Lightweight PuTTY-inspired SSH client. .NET 10 (`net10.0`), Avalonia 12, SkiaSharp, XtermSharp.Net (NuGet), SSH.NET.

## Rules
- If anything is doubtful or contradictory, stop and ask — do not guess or hallucinate.
- Keep changes consistent with existing project structure and conventions.

## Current state (verified)
- `0.2.0` is the current version (`Directory.Build.props`) and is tagged `v0.2.0` (`docs/changelog.md`).
- Terminal engine/control is external: NuGet `XtermSharp.Net` / `XtermSharp.Net.Avalonia` (`[0.2.0]`). No in-repo `CsSshClient.Terminal` project; Desktop bridges `ISshSession -> ITerminalTransport` via `SshTerminalTransportAdapter`.

## Quick check
- `dotnet build CsSshClient.slnx -c Debug`
- `dotnet test CsSshClient.slnx --no-build`

## Dev docs
- `docs/development/build-and-test.md` — commands, toolchain pins, test quirks.
- `docs/development/architecture.md` — project boundaries, scope exclusions, spec index.
- `docs/development/threading.md` — SSH/terminal/UI thread contract.
- `docs/development/documentation.md` — docs/comment rules.
- `docs/development/git-workflow.md` — commit/tag convention.
- `docs/development/dev-commands.md` — `tools/dev.ps1` / `just` command reference.
- `docs/references.md` — external references & dependencies.
