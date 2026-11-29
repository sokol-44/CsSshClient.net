# LightSshClient — AI Coding Agent Instructions

## Current State (read before planning work)
- **Milestone 1 is complete**: `Core` implements the domain records, `ISshSession` / `ITerminalBridge` / `ISessionStorage`, and `JsonSessionStorage`. `Ssh` and `Terminal` still have no source files; `Desktop` only has `Program.cs` / `App.axaml` and opens an empty window. `Ssh.Tests` still has the template `UnitTest1`; `Terminal.Tests` has a working Avalonia headless smoke test.
- `docs/*` describe the target design. Follow `docs/05-implementation-roadmap.md` milestones in order; do not scaffold UI before `Core` and `Ssh` compile and pass tests.
- No CI, linter, formatter, or codegen config exists. Build + tests are the only verification gates.

## Build & Test
- The solution is **`LightSshClient.slnx`**, not `.sln`; commands using `.sln` will fail.
- Build: `dotnet build LightSshClient.slnx -c Debug`
- All tests: `dotnet test LightSshClient.slnx --no-build` (`--no-build` requires the build step first).
- One test project: `dotnet test tests/LightSshClient.Terminal.Tests/LightSshClient.Terminal.Tests.csproj`
- One test: append `--filter FullyQualifiedName~KeyMapper`
- Toolchain: .NET 10 SDK, `net10.0`, and `TreatWarningsAsErrors=true` from `Directory.Build.props`; keep the build warning-free.
- Tests use xUnit v3 `3.2.2`, not 4.x: `Avalonia.Headless.XUnit 12.1.6` throws `MissingMethodException` against xUnit 4. Test projects must keep `<OutputType>Exe</OutputType>` for xUnit v3.

## Architecture & Dependency Rules
- `src/LightSshClient.Core`: pure domain models, interfaces, JSON storage. **Zero NuGet dependencies** (BCL only). `JsonSessionStorage` writes `sessions.json` and `known_hosts.json` under `%APPDATA%/LightSshClient`; its `string baseDirectory` constructor exists for tests.
- `src/LightSshClient.Ssh`: references `Core` and `SSH.NET` (currently `2026.0.1`). Never reference Avalonia, SkiaSharp, or `Terminal`.
- `src/LightSshClient.Terminal`: references `Core`, `Avalonia.Skia` (Avalonia `12.1.6`). Never reference `SSH.NET` or `Ssh`; communicate only via `ISshSession` / `ITerminalBridge`.
- `src/LightSshClient.Desktop`: composition root; references `Core`, `Ssh`, `Terminal` and uses `Microsoft.Extensions.DependencyInjection` + `CommunityToolkit.Mvvm`. Keep XtermSharp buffer manipulation out of views.

## Scope Constraints (DO NOT IMPLEMENT)
- No mRemoteNG features: no session folder trees, inherited folder settings, docking/multi-pane layouts, SFTP file browsers, or encrypted password vaults.
- Auth is SSH private keys (OpenSSH and PuTTY `.ppk` v2/v3) plus interactive keyboard/password prompts in the terminal stream.
- Persist only non-secret metadata (`Host`, `Port`, `Username`, `PrivateKeyPath`, `FontSize`, etc.) in `sessions.json`; never store passwords or passphrases.

## Threading & Rendering
- `ShellStream` reads run on a background thread. `XtermSharp` is not thread-safe: guard `Feed`, `Resize`, and render reads with a `System.Threading.Lock`, and never await I/O while holding it.
- `DataReceived` memory is valid only for the callback duration; copy if retaining it.
- Batch UI redraws with a ~16 ms DispatcherTimer and a dirty flag; never `Dispatcher.UIThread.Post` per network packet.
- Cancelling the read loop before disposing `ShellStream` / `SshClient` is required to avoid `ObjectDisposedException` races.

## Reference Specs
Read the relevant file in `docs/` before implementing a module (note they may lag the current csproj/config state):
- `docs/00-architecture-and-boundaries.md` — DAG, DI, threading
- `docs/01-core-contracts.md` — models and interfaces
- `docs/02-ssh-and-ppk-spec.md` — SSH.NET and `.ppk` parsing
- `docs/03-terminal-and-skia-rendering.md` — XtermSharp/Skia renderer
- `docs/04-avalonia-ui-and-mvvm.md` — views and MVVM
- `docs/05-implementation-roadmap.md` — milestone order and DoD gates
- `docs/06-testing-and-verification.md` — test vectors and acceptance criteria
