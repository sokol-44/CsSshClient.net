# Architecture & Dependency Rules

- `src/LightSshClient.Core`: pure domain models, interfaces, JSON storage. **Zero NuGet dependencies** (BCL only). `JsonSessionStorage` writes `sessions.json` and `known_hosts.json` under `%APPDATA%/LightSshClient`; its `string baseDirectory` constructor exists for tests.
- `src/LightSshClient.Ssh`: references `Core` and `SSH.NET` (currently `2026.0.1`, which parses OpenSSH **and** PuTTY `.ppk` v2/v3 natively — no custom adapter; prototype stashed in `stash/ppk-adapter/`). Never reference Avalonia, SkiaSharp, or `Terminal`.
- `src/LightSshClient.Terminal`: references `Core`, `Avalonia.Skia` (Avalonia `12.1.6`). Never reference `SSH.NET` or `Ssh`; communicate only via `ISshSession` / `ITerminalBridge`.
- `src/LightSshClient.Desktop`: composition root; references `Core`, `Ssh`, `Terminal` and uses `Microsoft.Extensions.DependencyInjection` + `CommunityToolkit.Mvvm`. Keep XtermSharp buffer manipulation out of views.

## Scope Constraints (DO NOT IMPLEMENT)
- No mRemoteNG features: no session folder trees, inherited folder settings, docking/multi-pane layouts, SFTP file browsers, or encrypted password vaults.
- Auth is SSH private keys (OpenSSH and PuTTY `.ppk` v2/v3) plus interactive keyboard/password prompts in the terminal stream.
- Persist only non-secret metadata (`Host`, `Port`, `Username`, `PrivateKeyPath`, `FontSize`, etc.) in `sessions.json`; never store passwords or passphrases.

## Reference Specs
Read the relevant spec in `prompt/<version>/` (current: `prompt/0.1.0/`) before implementing a module (note they may lag the current csproj/config state):
- `prompt/0.1.0/00-architecture-and-boundaries.md` — DAG, DI, threading
- `prompt/0.1.0/01-core-contracts.md` — models and interfaces
- `prompt/0.1.0/02-ssh-and-ppk-spec.md` — SSH.NET and `.ppk` parsing
- `prompt/0.1.0/03-terminal-and-skia-rendering.md` — XtermSharp/Skia renderer
- `prompt/0.1.0/04-avalonia-ui-and-mvvm.md` — views and MVVM
- `prompt/0.1.0/05-implementation-roadmap.md` — milestone order and DoD gates
- `prompt/0.1.0/06-testing-and-verification.md` — test vectors and acceptance criteria
- `prompt/0.1.0/07-versioning-and-spec-schema.md` — SemVer rules, `prompt/<version>/` spec schema
