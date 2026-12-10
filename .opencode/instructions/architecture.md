# Architecture & Dependency Rules

- `src/CsSshClient.Core`: pure domain models, interfaces, JSON storage. **Zero NuGet dependencies** (BCL only). `JsonSessionStorage` writes `sessions.json` and `known_hosts.json` under `%APPDATA%/CsSshClient`; its `string baseDirectory` constructor exists for tests.
- `src/CsSshClient.Ssh`: references `Core` and `SSH.NET` (currently `2026.0.1`, which parses OpenSSH **and** PuTTY `.ppk` v2/v3 natively - no custom adapter). Never reference Avalonia, SkiaSharp, or terminal UI packages.
- Terminal engine/control is external (0.2.0): NuGet `XtermSharp.Net` / `XtermSharp.Net.Avalonia` (`0.2.0`, repo `github.com/sokol-44/XtermSharp.Net`, DeepWiki `https://deepwiki.com/sokol-44/XtermSharp.Net`). No in-repo `CsSshClient.Terminal` project.
- `src/CsSshClient.Desktop`: composition root; references `Core`, `Ssh`, and `XtermSharp.Net.Avalonia` NuGet package; uses `Microsoft.Extensions.DependencyInjection` + `CommunityToolkit.Mvvm`. Bridges `ISshSession` -> `ITerminalTransport` via `SshTerminalTransportAdapter`. Keep XtermSharp buffer manipulation out of views.

## Scope Constraints (DO NOT IMPLEMENT)
- No mRemoteNG features: no session folder trees, inherited folder settings, docking/multi-pane layouts, or encrypted password vaults.
- SFTP (minimal transfer panel, 0.1.11) and port forwarding/ProxyJump are IN SCOPE (user-approved 2026-11-23); SFTP is a lightweight panel, not a full browser.
- Auth is SSH private keys (OpenSSH and PuTTY `.ppk` v2/v3) plus interactive keyboard/password prompts in the terminal stream.
- Persist only non-secret metadata (`Host`, `Port`, `Username`, `PrivateKeyPath`, `FontSize`, etc.) in `sessions.json`; never store passwords or passphrases.

## Reference Specs
Read the relevant spec in `docs/project-prompts/<version>/` (current: `docs/project-prompts/0.1.0/`) before implementing a module (note they may lag the current csproj/config state):
- `docs/project-prompts/0.1.0/00-architecture-and-boundaries.md` — DAG, DI, threading
- `docs/project-prompts/0.1.0/01-core-contracts.md` — models and interfaces
- `docs/project-prompts/0.1.0/02-ssh-and-ppk-spec.md` — SSH.NET and `.ppk` parsing
- `docs/project-prompts/0.1.0/03-terminal-and-skia-rendering.md` — XtermSharp/Skia renderer
- `docs/project-prompts/0.1.0/04-avalonia-ui-and-mvvm.md` — views and MVVM
- `docs/project-prompts/0.1.0/05-implementation-roadmap.md` — milestone order and DoD gates
- `docs/project-prompts/0.1.0/06-testing-and-verification.md` — test vectors and acceptance criteria
- `docs/project-prompts/0.1.0/07-versioning-and-spec-schema.md` — SemVer rules, `docs/project-prompts/<version>/` spec schema

