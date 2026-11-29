# LightSshClient

A lightweight, PuTTY-inspired desktop SSH client for Windows, Linux, and macOS.
Single-window terminal sessions with saved connection profiles — no docking
layouts, SFTP browsers, or credential vaults.

## Technologies

| Area | Technology | Version |
| --- | --- | --- |
| Runtime / SDK | .NET | 10.0 (`net10.0`) |
| UI framework | Avalonia (+ Skia, Fluent theme, Inter font) | 12.1.6 |
| SSH transport | SSH.NET (native OpenSSH + PuTTY .ppk v2/v3 parsing) | 2026.0.1 |
| MVVM | CommunityToolkit.Mvvm | 8.4.2 |
| Dependency injection | Microsoft.Extensions.DependencyInjection | 11.0.0 |
| Terminal engine | XtermSharp (vendored in `src/LightSshClient.Terminal/XtermEngine/`, upstream `1bed529`) + NStack.Core | 0.12.0 |
| Unit tests | xUnit v3 (`xunit.v3.mtp-off`) | 3.2.2 |
| UI tests | Avalonia.Headless.XUnit | 12.1.6 |
| Test platform | Microsoft.NET.Test.Sdk / xunit.runner.visualstudio | 18.12.0 / 4.0.1 |

xUnit is pinned to v3 `3.2.2`: `Avalonia.Headless.XUnit 12.1.6` is compiled
against it and fails with xUnit 4.x.

## Architecture

Strict dependency graph, all arrows toward `Core`
(details: `docs/prompt/0.1.0/00-architecture-and-boundaries.md`):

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

Live-rig acceptance (requires the LAN test server, see `docs/prompt/0.1.0/06` §3):

```powershell
dotnet run --project tools/RigProbe            # all 39 scenarios
dotnet run --project tools/RigProbe -- flood   # single scenario filter
```

Coverage-guided fuzzing (0.1.5; SharpFuzz 2.2.0 + libfuzzer-dotnet, see
`docs/prompt/0.1.5/fuzz-report.md`):

```powershell
dotnet tool install --global SharpFuzz.CommandLine --version 2.2.0  # one-time
tools/fuzz-all.ps1 -Seconds 60                 # all 4 targets, PASS/FAIL summary
tools/fuzz.ps1 -Target terminal -Seconds 180   # single target
tools/fuzz-repro.ps1 -Target terminal -InputFile <artifact>  # replay a finding
```

Only project assemblies are instrumented (Core/Terminal/Ssh allowlist).
The libFuzzer engine auto-downloads to gitignored `tools/.fuzz/`.

## Project Status

0.1.0 baseline: all five milestones complete — Core contracts/JSON storage;
the SSH layer (`SshNetSession`, TOFU host-key verification, keyboard-interactive
+ password auth, native OpenSSH/`.ppk` key loading); the terminal layer
(vendored XtermSharp engine, KeyMapper, thread-safe bridge, 60 FPS Skia
renderer); the desktop UI (quick-connect, saved sessions, tabs, dialogs,
DI/MVVM); integration hardening (`tools/RigProbe` live-rig driver).

0.1.1 (PATCH, complete): test-coverage expansion — 300 unit tests
(15 Core + 43 Ssh + 205 Terminal + 37 Desktop) and 31/31 rig scenarios
(auth, TOFU, SIGWINCH, vim/htop/tmux, flood, urandom-fuzz, vttest menus 1–3,
7 ncurses programs, 4 MB bidirectional transfer, connect-timeout). 16
vendor-engine fixes (DECALN, DECCOLM, RIS/DECSTR, origin-mode clamp, DECOM,
null-cell extraction, DEC charset designators, LNM, cursor-hidden state,
parameterless OSC; hostile-stream hardening: opt-in engine logging, OSC
slice-boundary off-by-one, UTF-8-mode C1 semantics — raw 0x80–0x9F bytes are
payload/replacement chars, never controls — and continuation-validating
UTF-8 print decoding) + auth-prompt display bound. vttest score 67/110
(`docs/prompt/0.1.1/vttest-scorecard.md`); SSH.NET 2026.0.1 security
verification (`docs/prompt/0.1.1/sshnet-verification.md`); annotated SSH
checklist (`docs/prompt/0.1.1/ssh-checklist-annotated.md`). See
`docs/prompt/0.1.0/05-implementation-roadmap.md` for gates and
`docs/prompt/0.1.1/todo.md` for the PATCH task log.

0.1.2 (complete, tagged v0.1.2): debug/verbose diagnostics — 333 unit tests
(23 Core + 59 Ssh + 205 Terminal + 46 Desktop) and 32/32 rig scenarios
(new: `debug-events`). Three verbosity levels (`debug1:/2:/3:` prefixes,
OpenSSH-style): Core `DebugLog` hub (BCL-only, multicast sinks, stderr
default), session/TOFU/auth lifecycle events, and SSH.NET internal logs
bridged via `SshDiagnostics.Enable` (banners, KEX offers, cipher/MAC
creation, disconnect codes). GUI: read-only diagnostics window
(Ctrl+Shift+D, ring buffer 5000 lines, level selector); env
`LIGHTSSH_DEBUG=1|2|3` enables at startup. Secrets never logged at any
level (redaction by construction + regression tests + live rig probe).
Gap register: `docs/todo-debug.md`; task log: `docs/prompt/0.1.2/todo.md`.

0.1.3 (complete, tagged v0.1.3): command-line parameters — 394 unit tests
(69 Core + 66 Ssh + 205 Terminal + 54 Desktop) and 33/33 rig scenarios
(new: `cli-options`). OpenSSH-style CLI for implemented features:
`-l user -p port -i keyfile -c ciphers -o Key=Value -v/-vv/-vvv -V`,
positional `[user@]host`, `--`; auto-connect tab when host+user present.
Cipher preference (`SessionProfile.Ciphers`) reorders SSH.NET negotiation,
validated pre-connect. Unsupported spec switches (-A -b -f -g -L -N -R -s
-T -t) fail fast with exit 2 (never silently ignored). Gap register:
`docs/todo-command-line.md`; task log: `docs/prompt/0.1.3/todo.md`.

0.1.4 (complete, tagged v0.1.4): Windows OpenSSH-compatible SSH agent
authentication — 430 unit tests (71 Core + 98 Ssh + 205 Terminal + 56
Desktop) and 36/36 rig scenarios (new: `agent-custom-pipe`,
`agent-system-listing`, `agent-fallback`). Agent identities are offered
first (OpenSSH parity); endpoint resolution `SSH_AUTH_SOCK` →
`\\.\pipe\openssh-ssh-agent`; `-o IdentityAgent=none|SSH_AUTH_SOCK|<path>`
CLI + persisted profile field. Framed protocol client (uint32 BE, 256 KB
cap, 2 s connect / 5 s I/O budgets), RSA SHA-2 sign flags, graceful
fallback to keyfile/password when the agent is stopped or empty. No
reflection: `AgentAuthenticationMethod` subclasses SSH.NET's publickey
method with an agent-backed `IPrivateKeySource`. Agent forwarding stays
out of scope. Gap register: `docs/todo-agents.md`; task log:
`docs/prompt/0.1.4/todo.md`.

0.1.5 (complete, tagged v0.1.5): extended fuzzing — coverage-guided
SharpFuzz/libFuzzer campaigns over 4 hostile-input targets (terminal
parser, CLI, JSON storage, agent protocol), instrumenting ONLY project
assemblies (Core/Terminal/Ssh allowlist; SSH.NET/Avalonia/SkiaSharp/NStack
never touched). 452 unit tests (71 Core + 98 Ssh + 227 Terminal + 56
Desktop) and 36/36 rig scenarios. **8 vendored-engine bugs found and
fixed**: CAN/SUB swallowed inside DCS (EXECUTABLES range off-by-one),
truncated SGR 38/48 index crash, null title report NRE, RI above scroll
region Y=-1, and 4 count-amplification DoS hangs (SU/SD, IL/DL, REP ×2,
CHT/CBT — all count-driven loops now clamped). +22 regression tests.
Tooling: `tools/fuzz.ps1` / `fuzz-all.ps1` / `fuzz-repro.ps1`, seeds +
dictionary, pinned SharpFuzz 2.2.0 + libfuzzer-dotnet v2025.05.02.0904.
Report: `docs/prompt/0.1.5/fuzz-report.md`; task log:
`docs/prompt/0.1.5/todo.md`. Roadmap proposals beyond 0.1.5:
`docs/roadmap-proposals.md`.

0.1.6 (complete): terminal UX quick wins — 500 unit tests (85 Core + 105 Ssh
+ 236 Terminal + 74 Desktop) and 38/38 rig scenarios (new:
`keepalive-interval`, `connect-timeout-override`). Scrollback search
(Ctrl+Shift+F; vendored SearchService wired through TerminalBridge,
wrap-around next/prev, match highlights, stale-snapshot invalidation;
vendor edit: OrdinalIgnoreCase). Font zoom Ctrl+=/-/0 (6–72 pt, persisted
to saved profiles, status-bar indicator, SIGWINCH preserved). Profile
`KeepAliveInterval` (default 15 s, 0=off) + `ConnectTimeout` (default 10 s)
with CLI `-o KeepAlive=` / `-o ConnectTimeout=` (strict ranges, exit 2).
Opt-in `AutoReconnect` (transport drops only; 1→30 s exponential backoff,
countdown banner + Cancel; auth/host-key failures never automated).
Spec: `docs/0.1.6-add-terminal-ux.md`; task log: `docs/prompt/0.1.6/todo.md`.

0.1.7 (complete): color & clipboard OSC support — 557 unit tests (87 Core +
105 Ssh + 286 Terminal + 79 Desktop) and 39/39 rig scenarios (new:
`osc-colors`). OSC 4/104 palette set/reset/query, OSC 10/11/12 + 110/111/112
default fg/bg/cursor (renderer ColorContext with per-session palette cache;
RIS and DECSTR restore theme colors). OSC 52 clipboard security-gated:
write default DENY (one diagnostic line), read default ALLOW (deny → empty
answer), ~1 MiB caps, strict base64+UTF-8; engine events → bridge → UI
thread. Profile flags `AllowOsc52Write`/`AllowOsc52Read` persisted.
**Vendored-parser fix**: OscPut dropped the first payload byte of every OSC
since 0.1.0 (titles lost their first char; color OSCs misrouted to id 0).
Gap register: `docs/todo-color-osc.md`; task log: `docs/prompt/0.1.7/todo.md`.
Terminal fuzz smoke found+fixed 4 engine crashes (DCH, DECRQCRA, Print —
stale cursor/margins after DECCOLM shrink; CSI 1J last-row unwrap); each has
an artifact-replay regression test (`FuzzCrashRegressionTests`). Compatibility
sheet: `docs/terminal-compatibility.md` (vttest template + `(**)` features).

## Versioning

The project follows [Semantic Versioning 2.0.0](https://semver.org/spec/v2.0.0.html):
`MAJOR.MINOR.PATCH`.

- **MAJOR** — incompatible changes to persisted data formats (`sessions.json`,
  `known_hosts.json`), the Core public contracts, or CLI/config behavior.
- **MINOR** — backwards-compatible features (new UI capabilities, new auth
  methods, terminal-emulation improvements).
- **PATCH** — backwards-compatible bug fixes (rendering artifacts, transport
  fixes, vendor-engine corrections).

Current version: **0.1.7** (color & clipboard OSC support: palette/default
color OSCs, security-gated OSC 52 clipboard; see `docs/prompt/0.1.7/`).
0.1.0 baseline: all five roadmap milestones complete; the public surface
may still change before 1.0.0.
The version is set centrally in `Directory.Build.props` (`<Version>`) and
propagates to every assembly.

Specs are versioned alongside releases: `docs/prompt/<version>/` holds the
specification set that produced that version (governing set: `docs/prompt/0.1.0/`).
MINOR/MAJOR work copies the previous set to `docs/prompt/<new-version>/` and
amends it there; PATCH work adds only `plan.md`/`todo.md` linking to the base set.

## Documentation

- `docs/usage.md` — user guide: connecting, authentication, shortcuts, data files.
- `docs/README.md` — documentation index.
- `docs/prompt/0.1.0/00`–`07` — architecture, contracts, SSH/PPK spec, rendering, UI,
  roadmap, test vectors, and versioning schema (governing set).
- `docs/prompt/0.1.1/plan.md` + `todo.md` — current PATCH work plan (links to 0.1.0 specs).
- `AGENTS.md` + `.opencode/instructions/` — rules for AI coding agents.
