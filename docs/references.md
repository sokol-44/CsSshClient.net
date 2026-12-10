# External References & Dependencies

Analysis of every external library, vendored project, runtime, and tooling
reference used by C#sshClient.net, captured for future AI-agent and contributor
use. Each entry records **identity, version, license, where it is used, the APIs
we depend on, and the quirks we have hit**. DeepWiki-backed entries cite the
upstream repository so an agent can re-query with `tools.deepwiki.*`.

Companion auto-loaded instruction: `.opencode/instructions/references.md`.
Index of all docs: [README.md](README.md).

## How to analyze a new reference (workflow)

**User directive (2026-11-24):** query DeepWiki MCP for tool instructions BEFORE
running an unfamiliar tool or changing its flags — do not blindly poke with
different parameter combinations; this saves tokens and avoids GUI/hang traps.
Examples: PerfView CLI syntax was resolved from `microsoft/perfview`
(`/NoGui UserCommand GCStats <file>`, qualifiers first, no dash on command token).

When a new dependency / vendored project / tool is added, do all of these in the
same work session:

1. Add it to the inventory table below and to the per-reference section.
2. If it is a GitHub project with a DeepWiki index, query it:
   - `tools.deepwiki.read_wiki_structure({ repoName: "owner/repo" })` to see topics.
   - `tools.deepwiki.read_wiki_contents({ repoName: "owner/repo" })` for the overview.
   - `tools.deepwiki.ask_wiki_question({ repoName, question })` for targeted API/
     threading / parsing questions.
3. Record version + license + the exact commit/tag we vendored or pinned.
4. Record the *project-specific* usage (which files, which symbols) and any
   gotchas discovered (add to the relevant `docs/todo/todo-*.md` gap register too).
5. Update `README.md` technology table and `AGENTS.md` current-state if the
   reference changes a version or adds a capability.
6. Persist findings to Serena memory (`core` / `tech_stack`) when available.

DeepWiki is configured in `opencode.json` (remote `https://mcp.deepwiki.com/mcp`).
For library *API syntax* prefer `context7`; for repository *architecture* prefer
`deepwiki`. Microsoft APIs use `microsoft-learn`.

## Inventory (runtime + build + tooling)

| Name | Kind | Version / commit | License | Where used | Upstream |
|---|---|---|---|---|---|
| .NET SDK / runtime | runtime | 10.0 (`net10.0`) | MIT | all projects | microsoft/dotnet |
| Avalonia | UI framework | 12.1.6 | MIT | Desktop, Terminal (Skia), tests | AvaloniaUI/Avalonia |
| Avalonia.Skia | Skia rendering | 12.1.6 | MIT | Terminal | AvaloniaUI/Avalonia |
| Avalonia.Desktop | desktop lifetime | 12.1.6 | MIT | Desktop | AvaloniaUI/Avalonia |
| Avalonia.Fonts.Inter | font | 12.1.6 | MIT | Desktop | AvaloniaUI/Avalonia |
| Avalonia.Themes.Fluent | theme | 12.1.6 | MIT | Desktop, tests | AvaloniaUI/Avalonia |
| Avalonia.Headless.XUnit | headless UI tests | 12.1.6 | MIT | Terminal.Tests, Desktop.Tests | AvaloniaUI/Avalonia |
| SSH.NET | SSH transport | 2026.0.1 (NuGet) | MIT | Ssh | sshnet/SSH.NET |
| Microsoft.Extensions.Logging.Abstractions | logging adapter | 8.0.3 | MIT | Ssh | dotnet/runtime (logging) |
| Microsoft.Extensions.DependencyInjection | DI | 11.0.0 | MIT | Desktop | dotnet/extensions |
| CommunityToolkit.Mvvm | MVVM | 8.4.2 | MIT | Desktop | CommunityToolkit/dotnet |
| NStack.Core | Unicode/strings | 0.12.0 | MIT | XtermSharp.Net dependency (transitive) | migueldeicaza/NStack |
| XtermSharp.Net / XtermSharp.Net.Avalonia | terminal engine/control | NuGet `0.2.0` | MIT | Desktop (NuGet) | sokol-44/XtermSharp.Net |
| Inconsolata | bundled terminal font | google/fonts @ `5026800` (2026-11-30) | SIL OFL 1.1 | Desktop/Fonts (embedded) | google/fonts (`ofl/inconsolata`) |
| JetBrains Mono | bundled terminal font | JetBrainsMono @ `1937130` (2026-11-30) | SIL OFL 1.1 | Desktop/Fonts (embedded) | JetBrains/JetBrainsMono |
| Source Code Pro | bundled terminal font | source-code-pro @ `803b7e2` (2026-11-30) | SIL OFL 1.1 | Desktop/Fonts (embedded) | adobe-fonts/source-code-pro |
| Fixedsys Excelsior 3.01 | bundled terminal font | 3.010 (2007), file `FSEX301.ttf` | public domain / CC0 | Desktop/Fonts (embedded) | kika/fixedsys (original author Darien Valentine) |
| xUnit v3 | test framework | 3.2.2 (`xunit.v3.mtp-off`) | Apache-2.0 | all test projects | xunit/xunit |
| xunit.runner.visualstudio | test runner | 4.0.1 | Apache-2.0 | all test projects | xunit/xunit |
| Microsoft.NET.Test.Sdk | test platform | 18.12.0 | MIT | all test projects | microsoft/vstest |
| coverlet.collector | coverage | 10.1.1 | MIT | all test projects | coverlet-coverage/coverlet |
| SharpFuzz.CommandLine | fuzz instrumentation CLI | 2.2.0 (global tool) | MIT | tools/ (dev only) | Metalnem/sharpfuzz |
| libFuzzer-dotnet | fuzz engine | v2025.05.02.0904 | Apache-2.0 | tools/ (dev only) | (libfuzzer-dotnet) |
| SharpFuzz (core) | fuzz runtime | 2.x | MIT | Fuzz target harness | Metalnem/sharpfuzz |
| fuzz-config.json | fuzz campaign config (engine/defaults/instrumentation/paths) | 1 | — | tools/ (dev only) | — |
| fuzz-targets.json | fuzz target registry (enabled/seeds/corpus/overrides) | 1 | — | tools/ (dev only) | — |
| PuTTY (external) | reference client / keygen | installed at `C:\Program Files\Internet\PuTTY` | MIT | manual testing, .ppk v2/v3 | (PuTTY) |
| OpenSSH sshd | test server | LAN rig | BSD | tools/RigProbe | openssh |
| PerfView | profiling viewer | 4.0.2 (winget) | MIT | dev-only, local profiling | microsoft/perfview |
| dotnet-dump / dotnet-gcdump | heap/lock diagnostics | 10.0.750501 (global tools) | MIT | dev-only, local profiling | dotnet/diagnostics |
| SpeedScope | flamegraph viewer | 1.25.0 (`bun add -g`) | MIT | dev-only, trace viewing | jlfwong/speedscope |
| Roslynator CLI / Analyzers | static analysis | 1.0.1 / 5.0.1 | Apache-2.0 | dev-only, local gate | dotnet/roslynator |
| dotnet format | style check | SDK-integrated 10.0.404 | MIT | dev-only, local gate | dotnet/format |
| BenchmarkDotNet | micro-benchmarks | 0.15.8 (pinned 0.1.20) | MIT | dev-only, standalone `tools/Benchmarks/` (out of slnx) | dotnet/BenchmarkDotNet |
| just | command runner | 1.59.0 via winget (planned 0.1.22) | MIT | dev-only, justfile wrapper | casey/just |
| Pandoc | format conversion | 3.14 via winget (`JohnMacFarlane.Pandoc`) | GPL-2.0 | dev-only, HTML -> Markdown (e.g. PerfView GCStats report) | jgm/pandoc |
| procdump | native crash dump capture | 12.02 (local install, not on PATH) | Sysinternals EULA (free) | dev-only, `dev.ps1 dump-capture` | microsoft/sysinternals |
| tools-config.json | external-tool path config (committed schema) | 1 | — | tools/ (dev only) | — |
| tools-config.local.json | per-machine external-tool paths (gitignored) | 1 | — | tools/ (dev only) | — |

## DeepWiki MCP repo index (dev tooling)

DeepWiki is configured in `opencode.json` (remote `https://mcp.deepwiki.com/mcp`).
Use `tools.deepwiki.read_wiki_structure({ repoName })` to list topics,
`read_wiki_contents` for the overview, `ask_wiki_question({ repoName, question })`
for targeted questions. All repos below were verified indexed 2026-11-24.
Prefer `context7` for library API syntax, `deepwiki` for repository architecture.

| Tool / repo | Status | DeepWiki repo | Notes |
| --- | --- | --- | --- |
| PerfView | installed 2026-11-24 | `microsoft/perfview` | 4.0.2 via `winget install --id Microsoft.PerfView`; NOT a NuGet global tool. |
| dotnet-dump / gcdump / trace / counters | installed (gcdump 2026-11-24) | `dotnet/diagnostics` | 10.0.750501; dump pauses target → local profiling only. |
| SpeedScope | installed 2026-11-24 | `jlfwong/speedscope` | `bun add -g speedscope` v1.25.0 (bun/bunx mandate). |
| Roslynator CLI + Analyzers | installed 2026-11-24 | `dotnet/roslynator` | GitHub `JosefPihrt/Roslynator` redirects here; DeepWiki has NO index for that name. |
| dotnet format | SDK-integrated | `dotnet/format` | Secondary engine reference: `dotnet/roslyn`. Never sweep vendored `XtermEngine/`. |
| BenchmarkDotNet | used 0.1.20 | `dotnet/BenchmarkDotNet` | Pin 0.15.8 stable (preview 0.16.0 exists); standalone project, out of slnx. |
| just | planned (0.1.22) | `casey/just` | Root justfile wraps `tools/dev.ps1`; `set shell := ["pwsh", ...]`; avoid `[arguments]`/`[positional-arguments]` on pwsh <7.4. |
| Pandoc | installed 2026-11-24 (user) | `jgm/pandoc` | 3.14 via winget `JohnMacFarlane.Pandoc`; HTML -> Markdown conversion of PerfView `*.gcStats.html`. |
| SSH.NET / SharpFuzz / xterm.js | existing stack | `sshnet/SSH.NET`, `Metalnem/sharpfuzz`, `xtermjs/xterm.js` | xterm.js is semantics reference only. |

Indexed: `sokol-44/XtermSharp.Net` - terminal engine/control library (DeepWiki https://deepwiki.com/sokol-44/XtermSharp.Net). Upstream origin `migueldeicaza/XtermSharp` not indexed; historical vendored source was in
`src/CsSshClient.Terminal/XtermEngine/` (removed in 0.2.0; now NuGet package).

Indexed (extracted library, 0.2.0): `sokol-44/XtermSharp.Net` — DeepWiki https://deepwiki.com/sokol-44/XtermSharp.Net (MCP: `read_wiki_structure` / `ask_wiki_question`, repoName `sokol-44/XtermSharp.Net`). Source: `src/XtermSharp.Net/` (nested repo) until Phase 6 migration removes `CsSshClient.Terminal`.

Install commands + verification outputs: `docs/todo/roadmap-proposals3-analysis.md`;
wrapper spec: `docs/project-prompts/0.1.22-add-dev-commands.md`.

## SSH.NET (`sshnet/SSH.NET`) — 2026.0.1

- **Upstream**: https://github.com/sshnet/SSH.NET ; DeepWiki repo `sshnet/SSH.NET`.
- **Used in**: `src/CsSshClient.Ssh/` — `SshNetSession`, `KnownHostsVerifier`, `AuthenticationPromptBridge`,
  `Agent*`, `SshDiagnostics`, cipher reordering (`ApplyCipherPreference`).
- **License**: MIT. AOT-compatible, .NET 8+; supports .NET Framework 4.6.2+, .NET Standard 2.0, .NET 8+.
- **Capabilities we rely on**: `SshClient`/`ShellStream`, `PrivateKeyFile` (OpenSSH + PuTTY v2/v3),
  `PasswordAuthenticationMethod`, `KeyboardInteractiveAuthenticationMethod`, `PrivateKeyAuthenticationMethod`,
  `ConnectionInfo` algorithm dictionaries, host-key verification callback, `ShellStream.ChangeWindowSize`,
  `BaseClient.KeepAliveInterval`, logging via `ILoggerFactory`.

### Key APIs / behavior

- `ShellStream`: Stream-based interactive shell. Opens a session channel, requests PTY + shell; incoming
  channel data appended to read buffer under `_sync`, waiters pulsed; `DataReceived` raised with a copy.
  `ReadLine`/`Expect` can block indefinitely by default. `ChangeWindowSize(cols, rows, width, height)` sends
  window-change; throws `ObjectDisposedException` if disposed; nonzero cols/rows take precedence over pixels.
  `WriteLine` uses `\r` with PTY, `\n` without. Not seekable.
- Threading: blocking reads wait on `_sync` for data or disposal; data callback takes the same lock. Do not
  hold a thread needed for channel callbacks while blocking. `Closed` raised on another thread.
- Keep-alive is a `BaseClient` setting: `KeepAliveInterval` default disabled (`-1 ms`); when enabled, client
  timer sends SSH `IgnoreMessage`, lock prevents concurrent sends; send failures logged by `BaseClient`.
- `PrivateKeyFile`: filename + optional passphrase; stream constructors exist. Recognizes PuTTY when text
  begins `PuTTY-User-Key-File`, otherwise parses PEM/OpenSSH markers. Supported: RSA, ECDSA, ED25519.
  OpenSSH `OPENSSH PRIVATE KEY`; PuTTY v2/v3 for the same key families. Encrypted: AES-CBC/CTR, DES-EDE3,
  ChaCha20-Poly1305; PuTTY encrypted uses `aes256-cbc`, v2 KDF for v2, Argon2 for v3. Unsupported versions/
  encryption/key types fail loudly (no silent accept).
- Auth ordering: methods tried in the order supplied to `ConnectionInfo.AuthenticationMethods`.
  `PrivateKeyAuthenticationMethod` tries its key algorithms in sequence, stopping on success or
  `PartialSuccess`. Keyboard-interactive uses `KeyboardInteractiveAuthenticationMethod` with
  `AuthenticationPrompt` event for responses (MFA capable). Auth method fallback is distinct from
  multi-key trial inside the public-key method.
- `ConnectionInfo.Encryptions` is `IOrderedDictionary<string, CipherInfo>` (2026.0.1) — our cipher
  preference reorders it after validation (`ApplyCipherPreference`).
- Strict KEX since 2024.1.0; rsa-sha2; AEAD; PQC (mlkem768x25519-sha256). See
  `docs/project-prompts/0.1.1/sshnet-verification.md`.

### Project-specific gotchas

- Our `SshNetSession` read loop runs on a background thread; cancel before disposing `ShellStream`/`SshClient`
  to avoid `ObjectDisposedException` races (threading rules).
- `ShellStream` memory is valid only for the callback duration — copy if retaining.
- We subclass SSH.NET's public-key method via `AgentAuthenticationMethod` (no reflection); `Session.SendMessage`
  is internal, so agent signing happens *before* `SendMessage` (base signs first) — `SshAgentException` →
  `Failure` is safe fallback.
- Keep-alive `0` in our profile maps to `Timeout.InfiniteTimeSpan` (disabled), not SSH.NET's `-1 ms`
  default; our default is 15 s.
- Redaction by construction: secrets never logged; rig probe uses a unique wrong secret (rig password==username
  makes substring checks false-positive).
- Agent pipe I/O: pipes `CanTimeout=false`, so we use async + cancellation with 2 s connect / 5 s I/O budgets.

### DeepWiki topics

Overview, Getting Started (install, basic connections), Core (Session/Connection/KeyExchange/Channels),
Client Types (SshClient shell, SftpClient, ScpClient), Advanced (port forwarding, async, proxy, logging),
Contributors (build/test/architecture). Page 4.3.2 "Interactive Shell" most relevant.

## XtermSharp (vendored `migueldeicaza/XtermSharp` @ `1bed529`)

- **Upstream**: https://github.com/migueldeicaza/XtermSharp (no DeepWiki entry known; vendored source in
  `src/CsSshClient.Terminal/XtermEngine/`, MIT, see `XtermEngine/LICENSE`).
- **Extracted library (0.2.0, in progress)**: https://github.com/sokol-44/XtermSharp.Net (NuGet `XtermSharp.Net` / `XtermSharp.Net.Avalonia`, MIT, `net8.0;net10.0`). DeepWiki: https://deepwiki.com/sokol-44/XtermSharp.Net. Parent migration to consume packages is Phase 6 (pending).
- **Related upstream (reference only)**: xterm.js `xtermjs/xterm.js` - our *terminal emulation semantics* are
  compared against xterm.js, but our engine is XtermSharp (.NET port lineage). DeepWiki repo `xtermjs/xterm.js`.
- **Used in**: `Terminal/XtermEngine/*` (engine), `Bridge/TerminalBridge.cs`, `Controls/TerminalControl.cs`,
  `Input/KeyMapper.cs`, vendored `SearchService`, `TerminalColorOscExtensions.cs` (0.1.7).
- **License**: MIT. Upstream targets `netstandard2.0`, predates nullable; we compile the whole Terminal project
  with `Nullable=disable` to keep vendor source pristine. Our own files opt in via `#nullable enable`.

### Key engine facts (from our vendored copy + audits)

- Thread-safety: NOT thread-safe. Guard `Feed`, `Resize`, and render reads with `System.Threading.Lock`; never
  await I/O holding it.
- Parser state machine: ESC/CSI/OSC/DCS/SOS/PM/APC introducers; "anywhere" transition rules installed for every
  state (CAN/SUB/ST/ESC/C1 controls). State-specific overrides win (OSC terminator handling, DCS passthrough
  unhook). `0x90` (DCS introducer) overwrites the earlier execute-and-ground entry.
- OSC framing: begins `ESC ]` or C1 `0x9D`; payload to `OscParser`; ends on BEL, ST (`0x9C`), ESC, CAN, SUB.
  CAN/SUB mark unsuccessful; ESC leaves parser in `ESCAPE`. Dispatch by numeric id; fallback if unregistered.
- Registered OSC handlers in xterm.js lineage: 4 (color set/report), 10/11/12 (fg/bg/cursor), 104/110/111/112
  (reset). OSC 52 appears only as a comment ("Manipulate Selection Data") in xterm.js `InputHandler.ts` — our
  OSC 52 support is implemented in `TerminalColorOscExtensions.cs` + engine events, not upstream.
- DCS: `ESC P` / C1 `0x90`; params/intermediates collected until final byte `0x40-0x7E` → `DCS_HOOK` →
  `DCS_PASSTHROUGH`; payload via `DCS_PUT`; DEL ignored; ESC/ST/CAN/SUB unhook (CAN/SUB abort).
- EXECUTABLES range bug fixed in 0.1.5: `r(0x00,0x19)` was exclusive-of-high and wrongly included CAN; fix
  `0x00-0x17, 0x19, 0x1c-0x1f` + CAN/SUB handler cleanup. Parser "anywhere" rules are OVERRIDDEN by later
  per-state rules (`TransitionTable.Add` overwrites).
- OSC dispatcher strips the leading OSC id: handler `data` for OSC 10 is the spec itself; continuation pairs
  start at `parts[1]`.
- Vendored parser bug (since 0.1.0) fixed in 0.1.7: `OscPut` block started at `i+1` but dispatcher does not
  re-inject the triggering byte → first payload byte of EVERY OSC dropped. Fix: `block = data[i..j)`, scan
  `j = i+1`, `i = j-1` (terminator runs `OscEnd` next).
- UTF-8-mode C1 semantics (0.1.1): raw `0x80-0x9F` are never controls — remap to `NonAsciiPrintable` in all
  states; stray raw bytes print U+FFFD. Print decoder validates continuations (lead+CR no longer swallows CR).
- LNM mode 20 → `ConvertEol`.

### Parser robustness fixes (0.1.5 / 0.1.7)

- SGR 38/48 truncated-tail → length guards + break.
- SU/SD, IL/DL, REP wrap-on, CHT/CBT count-amplification DoS → all count loops clamped (region height /
  rows-to-bottom / screenful / Cols); REP wrap-off breaks at margin.
- CSI 20/21t title-report NRE → `Title`/`IconTitle` default `""`.
- RI above non-zero scroll region Y=-1 → guard `Y > 0`.
- DECCOLM shrink stale cursor/margins (0.1.7): DCH `DeleteChars` now `RestrictCursor`; DECIC/DECDC X-clamp;
  DECRQCRA clamp AFTER origin offset + honor `rect.valid` + per-line length guards; Print entry X/Y clamp +
  per-glyph `right <= bufferRow.Length-1` + spacer-fit guard; CSI 1J last-row `Lines[j+1]` guard `j+1 < Rows`.
- DECCRA/DECRQCRA/ICH/DCH/ECH audited bounded.
- DECALN E-fill, DECCOLM ?40h+clear, RIS/DECSTR full reset (scroll region+margins+cursor-visible), origin-mode
  CUP clamp to ScrollBottom, DECOM home-cursor, translate-to-string null→space, DEC charset designators
  `'1'`/`'2'`, cursor-hidden field/property unified, parameterless numeric OSC dispatch + color-OSC silent
  no-ops (0.1.1).
- RIS **and** DECSTR reset colors (deliberate xterm deviation, spec 0.1.7 §4).

### Color / clipboard (0.1.7)

- Per-session `Palette[256]` + `ForegroundOverride/BackgroundOverride/CursorOverride` + monotonic `ColorVersion`
  (renderer cache key). OSC 4/104 palette, 10/11/12 + 110/111/112 defaults. OSC 52 clipboard security-gated:
  write default DENY (one diagnostic line), read default ALLOW (deny → empty answer); caps 1.4M b64 chars /
  1 MiB decoded; strict base64+UTF-8. Engine events → bridge → UI thread → `SendClipboardQueryResponse`.
- `TerminalOptions.AllowOsc52Write=false` / `AllowOsc52Read=true`. `SessionProfile.AllowOsc52Write/Read`
  persisted; `SessionFactory` passes to options.
- Renderer: per-frame `ColorContext` under lock, palette cached by `ColorVersion`, `canvas.Clear(effectiveBg)`.
- Gap register: `docs/todo/todo-color-osc.md` (X11 names, OSC 5/6/13-19/105/106/113-116 no-ops, no UI toggles).

### Fuzzing (0.1.5 / 0.1.26 refresh)

- libFuzzer engine v2025.05.02.0904 (auto-download to gitignored `tools/.fuzz/`), SharpFuzz 2.2.0 pinned.
  Platform-selected since 0.1.31: Windows -> `libfuzzer-dotnet-windows.exe`, Linux -> `libfuzzer-dotnet-debian`
  (`libfuzzer-dotnet-ubuntu` is the documented glibc sibling). Driver `tools/CsSshClient.Fuzz/` NOT in slnx. Targets (0.1.26):
  cli / json / agent / sshconfig (4). Instrumentation ALLOWLIST Core/Ssh dlls only (terminal engine moved to XtermSharp.Net; vendored XtermEngine was
  project code; never SSH.NET/Avalonia/SkiaSharp/NStack).
- 0.1.31: `tools/fuzz-config.json` `engine.platforms` map replaces the single `engine.exe` pin. Wine is
  detected dynamically (`Get-Command wine` + `wine --version`) and used only as a fallback for the
  Windows engine; without wine the campaign emits an unsupported-on-Linux notice instead of a PE launch.
- Scripts: `tools/dev-lib/fuzz-campaign.ps1` (Tees own campaign log!), `tools/dev-lib/fuzz-all.ps1`,
  `tools/dev-lib/fuzz-repro.ps1`. Replay invocation
  `Fuzz.exe <file> --target=<name>` (file FIRST — SharpFuzz reads `args[1]` literally).
- Every fixed fuzz crash MUST get a unit test (`FuzzCrashRegressionTests` replays committed artifacts under
  `tools/fuzz-findings/terminal/` with TerminalTarget slicing + synthetic triggers).
- Recovery probe: CAN aborts BEFORE DSR (ESC legitimately unhooks DCS → 2 replies is correct); sinks record
  SYNCHRONOUSLY (async `Task.Run`+Drain starved/false-crashed); stale campaign logs mis-triage — check
  artifact timestamps/PIDs.
- cli/json/agent targets clean. json ~65 exec/s = temp-file IO, not hang.
- 0.1.26 refresh: campaign config externalized to JSON — `tools/fuzz-config.json` (version/engine/defaults/
  instrumentation/paths) + `tools/fuzz-targets.json` (ordered target registry; per-target `overrides` with
  `seconds`/`max_len`/`timeout`/`extra_flags`; per-target `seeds`/`corpus` dirs). Precedence CLI > per-target
  > global > script default; missing/invalid config → fail fast, no silent fallback; unknown target → fail fast
  (runtime membership check in `fuzz-campaign.ps1`/`fuzz-repro.ps1`; `fuzz-all.ps1` + `dev.ps1 fuzz -Target all` iterate
  enabled registry entries). `tools/fuzz.dict` stays a native `-dict=FILE`; seeds/corpus stay separate dirs.
  Dict extended post-0.1.5: CLI `-o` keys (KeepAlive/ConnectTimeout/Answerback/ProxyJump/Compression + values
  none|zlib@openssh.com|zlib|ask|accept-new), unsupported probes -A/-b/-f/-g/-L/-N/-R/-s/-T/-t, JSON field
  tokens, terminal OSC/SGR/RIS tokens, agent rsa-sha2-256 + RSA cert keytypes.

### Compatibility sheet

`docs/terminal-compatibility.md` (vttest template + `(**)` features above vttest). vttest score 67/110
(`docs/project-prompts/0.1.1/vttest-scorecard.md`).

## Avalonia 12.1.6

- **Upstream**: https://github.com/AvaloniaUI/Avalonia (not in DeepWiki list? context7 for API).
- **Used in**: Desktop (views, DI, theming), Terminal (Skia control, `ICustomDrawOperation`), tests (headless).
- **License**: MIT.
- **Key facts / gotchas**:
  - `Avalonia.Headless.XUnit 12.1.6` is compiled against xUnit v3 3.2.2 — xUnit 4.x throws
    `MissingMethodException`. Test projects must keep `<OutputType>Exe</OutputType>`.
  - Headless pixel capture: TestApp `.UseSkia()` + `UseHeadlessDrawing=false`;
    `Bitmap.Save(stream, new PngBitmapEncoderOptions())` (Avalonia.Media.Imaging).
  - Headless compositor can return a STALE frame right after `InvalidateVisual` — poll with dispatcher
    turns (CaptureUntil pattern).
  - `IAsyncDataTransfer` has no `TryGetTextAsync` (extension on `IClipboard`); use `Avalonia.Input` +
    `Avalonia.Input.Platform`.
  - DataTransfer/DataTransferItem in `Avalonia.Input`.
  - Threading: UI thread; `Dispatcher.UIThread.Post`. Our terminal control uses a 16 ms dirty-flag timer.
  - `WinExe` exit codes need `Start-Process -PassThru -Wait` in pwsh.
  - Solution file is `.slnx`, not `.sln`.

## NStack.Core 0.12.0

- **Upstream**: https://github.com/migueldeicaza/NStack (dependency of vendored XtermSharp).
- **Used in**: Terminal (transitively, via XtermSharp). No direct references in our code.
- **License**: MIT.

## Bundled terminal fonts (0.1.36)

- **Assets**: `src/CsSshClient.Desktop/Fonts/*.ttf` embedded as resources
  (`LogicalName=Fonts.*`); full license texts in `Fonts/licenses/`.
- **Families / upstreams / licenses**:
  - Inconsolata — https://github.com/google/fonts (`ofl/inconsolata`, @ `5026800`) — SIL OFL 1.1.
  - JetBrains Mono — https://github.com/JetBrains/JetBrainsMono (@ `1937130`) — SIL OFL 1.1.
  - Source Code Pro - https://github.com/adobe-fonts/source-code-pro (@ `803b7e2`) - SIL OFL 1.1
    (Reserved Font Name "Source"; unmodified files shipped).
  - Fixedsys Excelsior 3.01 - https://github.com/kika/fixedsys - public domain / CC0
    (original author Darien Valentine; `FSEX301.ttf`, v3.010 2007; attribution in
    `src/CsSshClient.Desktop/Fonts/licenses/FixedsysExcelsior-PD-CC0.txt`).
- **API verified via Context7 `/mono/skiasharp`**: `SKTypeface.FromStream(Stream,int)`
  delegates to `SKFontManager.Default.CreateTypeface`; stream ownership transfers to Skia.
- **Runtime**: `BundledFonts.Register()` (Desktop composition root) → `FontCatalog`
  (Terminal, cached `Lazy<SKTypeface?>`) → `TerminalControl.FontFamily`. Unknown names
  keep the existing system fallback chain. Consolas/Courier New are proprietary and
  are NOT bundled (`docs/todo/todo-ui.md`).

## CommunityToolkit.Mvvm 8.4.2

- **Upstream**: https://github.com/CommunityToolkit/dotnet (context7 for API).
- **Used in**: Desktop ViewModels (`MainWindowViewModel`, `QuickConnectViewModel`, `TerminalViewModel`,
  `DiagnosticsViewModel`).
- **License**: MIT.

## Microsoft.Extensions.DependencyInjection 11.0.0

- **Used in**: Desktop composition root (`App.axaml.cs`).
- **License**: MIT.

## Microsoft.Extensions.Logging.Abstractions 8.0.3

- **Used in**: Ssh (`SshNetLoggerFactory` adapter → SSH.NET internal `ILogger`).
- **Pin reason**: same version SSH.NET 2026.0.1 depends on (direct use in `SshNetLoggerAdapter`).
- **License**: MIT.

## xUnit v3 3.2.2 + test platform

- **Packages**: `xunit.v3.mtp-off` 3.2.2, `xunit.runner.visualstudio` 4.0.1, `Microsoft.NET.Test.Sdk` 18.12.0,
  `coverlet.collector` 10.1.1, `Avalonia.Headless.XUnit` 12.1.6.
- **Used in**: all test projects. Test projects must keep `<OutputType>Exe</OutputType>` (xUnit v3 host).
- **License**: Apache-2.0 (xUnit), MIT (rest).

## SharpFuzz 2.2.0 (dev tooling)

- **Upstream**: https://github.com/Metalnem/sharpfuzz ; DeepWiki repo `Metalnem/sharpfuzz`.
- **Used in**: `tools/CsSshClient.Fuzz/` (NOT in slnx), dev-only global tool `SharpFuzz.CommandLine` 2.2.0.
- **License**: MIT.
- **Key facts**:
  - Bridges AFL/libFuzzer to .NET via assembly instrumentation + fork server + IPC.
  - APIs: `Fuzzer.Run`, `Fuzzer.OutOfProcess.Run`, `Fuzzer.LibFuzzer.Run`, `Fuzzer.RunOnce`. `LibFuzzer.Run` is
    the managed persistent runner (reads inputs via IPC from libFuzzer, resets coverage between runs; uncaught
    exception → crash; `RunAndIgnoreExceptions` ignores ordinary exceptions).
  - `Fuzzer.LibFuzzer.Run` falls back to reading a crash file passed as first arg when libFuzzer IPC is
    unavailable → replay: `dotnet bin/Target.dll path/to/crash-artifact`.
  - Instrumentation: `sharpfuzz` CLI modifies assemblies (dnlib). DLL-level selection in our script excludes
    `dnlib.dll`, SharpFuzz's own DLLs, harness DLL, `System.*.dll`; instruments the rest. Type-level:
    `-exclude` prefixes reject; with no `-include`, everything allowed; otherwise matching `-include` prefixes.
  - Fork server (AFL `Fuzzer.OutOfProcess`) is separate from `LibFuzzer` — use the latter on Windows.
  - Platforms: Linux/macOS AFL native; Windows libFuzzer (via WSL or native). Requires .NET 8+ for
    instrumentation; GNU make + gcc/clang for AFL.
  - Proven effective: CVE-2019-0980/0981, 100+ bugs in Json.NET/Markdig/AngleSharp/SixLabors.ImageSharp.

### DeepWiki topics

Overview, Architecture, Core Library (Fuzzer API, Instrumentation, Fork Server, Common), CLI, Integration
Guides (AFL, libFuzzer, .NET Core), Advanced (out-of-process, custom instrumentation, performance),
Development/Testing, Reference (dictionaries, scripts).

## libFuzzer-dotnet engine (dev tooling)

- **Pinned release**: `v2025.05.02.0904` (GitHub `Metalnem/libfuzzer-dotnet`); assets auto-downloaded to gitignored `tools/.fuzz/`:

  | Asset | Bytes | Platform |
  |---|---|---|
  | `libfuzzer-dotnet-windows.exe` | 1,512,448 | Windows; wine fallback on Linux |
  | `libfuzzer-dotnet-debian` | 820,008 | Debian Linux (primary on Linux) |
  | `libfuzzer-dotnet-ubuntu` | 827,976 | Ubuntu/glibc Linux (documented sibling) |

- **Used in**: fuzz campaigns (dev only). Not shipped.
- **License**: Apache-2.0.
- **Platform selection (0.1.31)**: `tools/fuzz-config.json` `engine.platforms` +
  `RuntimeInformation.IsOSPlatform`; native Linux asset gets `chmod +x` before launch. Wine is used only
  when the native asset is unavailable and `wine --version` is detected; otherwise an
  unsupported-on-Linux notice is emitted (no silent Windows-PE launch).
- **Run flow** (from our `tools/dev-lib/fuzz-campaign.ps1`):
  1. Publish target (`dotnet publish`).
  2. Instrument assemblies with `sharpfuzz` (allowlist above).
  3. Launch the selected engine with `--target_path=<exe>` / `--target_arg=--target=<name>` and corpus flags.
- **Wine on the Linux rig**: `wine-10.0 (Debian 10.0~repack-6)` (checked dynamically, never hardcoded).
- **Replay**: `Fuzz.exe <file> --target=<name>` (file FIRST).

## PuTTY (external reference client)

- **Installed at**: `C:\Program Files\Internet\PuTTY`. `puttygen.exe --version` opens the GUI and hangs the
  shell — never use as a CLI version check.
- **Used in**: manual testing and as the source of truth for `.ppk` v2/v3 key format (SSH.NET parses these
  natively, so no custom adapter).
- **License**: MIT.

## OpenSSH sshd (test server)

- **Used in**: `tools/RigProbe` live-rig acceptance (50 scenarios, incl. 0.1.37 `render-png-capture`, unblocked in 0.1.38). Requires LAN test server; see
  `docs/project-prompts/0.1.0/06-testing-and-verification.md` §3.
- **License**: BSD.
- **Users**: `testbash`/`testbash` (bash), `testssh`/`testssh` (vttest), `pwshdotnet` (agent-only,
  login shell `/usr/bin/pwsh`). `pwshdotnet` passwd entry:
  `pwshdotnet:x:1004:1004::/home/pwshdotnet:/usr/bin/pwsh`.
- **Agent login (verified 2026-11-27)**: Windows client `C:\Windows\System32\OpenSSH\ssh.exe`
  (not on PATH) with password/kbd-interactive disabled:

  ```powershell
  & 'C:\Windows\System32\OpenSSH\ssh.exe' -o BatchMode=yes -o ConnectTimeout=5 `
    -o StrictHostKeyChecking=yes -o PreferredAuthentications=publickey `
    -o PasswordAuthentication=no -o KbdInteractiveAuthentication=no `
    pwshdotnet@192.168.0.12 'whoami; $PSVersionTable.PSVersion.ToString(); (Get-Process -Id $PID).ProcessName'
  # pwshdotnet / 7.7.0 / pwsh, exit 0
  ```

  `-vv` confirms the server accepts the already-loaded agent ED25519 key
  `msokolowski@WAW-MS SHA256:+SNpkNtLVduQkXOZ2x4gIcsH6Wdrj1tp510Zqxydpu4`; no `-i` and no
  password prompt needed. `ssh-add -l` (read-only) is safe; adding a key via `ssh-add <file>` may
  hang on KeeAgent GUI confirmation. Host key already trusted (`ssh-keygen -F 192.168.0.12`).
- **Explicit-key CLI (verified 2026-12-03)**: `plink.exe -batch -ssh -noagent -i
  C:\cygwin64\home\msokolowski\.ssh\id_ed25519_alab.ppk pwshdotnet@192.168.0.12 'uname -a'`
  exits 0 with the kernel banner. OpenSSH `ssh.exe -i` with the on-disk
  `id_ed25519`/`id_rsa` is rejected (`Permission denied`); the authorized key is
  the PPK loaded in the agent, and Windows PuTTYgen CLI conversion to OpenSSH
  format blocks on a GUI confirmation. 0.1.38 `render-png-capture` therefore
  uses plink with `-i` (explicit, agent-free) instead of `ssh.exe`.
- **Headless capture gotcha (0.1.38)**: `AppBuilder.SetupWithoutStarting()`
  installs a SynchronizationContext that the headless harness never pumps, so
  any `await` after it suspends forever. RigProbe now performs all async child
  I/O before Avalonia bootstrap and keeps rendering synchronous. RigProbe is a
  dev-only project NOT in `CsSshClient.slnx`; build it explicitly before `dotnet run --no-build`.
- **State dumps (0.1.38)**: gitignored `tools/.dumps/`; triggered by Windows named event
  `Global\CsSshClient_DumpAndExit` or Unix SIGUSR1, or by `--watchdog-timeout` /
  `--crash-dump`. See `docs/usage.md` "Hang / crash diagnostics".
- **Remote shell**: commands execute in PowerShell Core 7.7.0 (`$PSHOME=/opt/microsoft/powershell/7`,
  `$PSEdition=Core`), so remote command strings use PowerShell syntax, not bash.
- **linux-parity inventory (verified 2026-11-27, agent-only SSH)**: NOT all `dev.ps1 linux-parity`
  tools are installed. Present: pwsh 7.7.0, dotnet SDK 10.0.404 + runtimes 10.0.15, git 2.47.3,
  pandoc 3.1.11.1, apt-get 3.0.4, all Debian checklist X11/font libs. Global dotnet tools
  (trace/counters/gcdump/dump 10.0.750501, outdated 4.9.0, Roslynator 1.0.1, SharpFuzz 2.3.0,
  ilspycmd 11.2.0.10050) exist in `/home/pwshdotnet/.dotnet/tools` but are NOT on PATH.
  Missing: `just`, `bun`, `cargo`, `dnf`, `wsl`, `speedscope`, standalone `dotnet-*` shims.
  `ilspycmd` shim fails with `CPU ISA level is lower than required`. Remote env: HOME/PATH/SHELL/
  PSModulePath/XDG_RUNTIME_DIR set; `SSH_AUTH_SOCK` and debug/tooling vars unset (no agent forwarding).
  `powershell.config.json` cannot set PATH (verified via Microsoft Learn) — use a profile snippet or
  symlinks; details in `.serena/memories/test_environment.md`.
- **Account setup applied (2026-11-29)**: `~/.config/powershell/{profile.ps1,Microsoft.PowerShell_profile.ps1,powershell.config.json}` written; `speedscope 1.25.0` + `PSScriptAnalyzer 1.25.0` installed in user scope; `bunx` symlink to `bun`. Authoritative working copy is `~/CsSshClient.net` (origin `https://github.com/sokol-44/CsSshClient.net.git`, branch `master`); sync with `git -C ~/CsSshClient.net pull --ff-only origin master` after pushing local commits. `dev.ps1 linux-parity` resolves just/bun/pandoc/dotnet-*; `cargo`/`dnf`/`wsl` remain absent by design. Do NOT use the older `~/git/LightSshClient` bundle clone.
- **PSScriptAnalyzer 1.25.0 (dev-only, 0.1.30)**: installed locally and on the rig. `Invoke-ScriptAnalyzer -Settings <hashtable>.psd1`; settings take precedence over CLI `-Severity`, so `lint` overrides the imported hashtable to honor its own `-Severity`. `Get-ScriptAnalyzerRule -Severity` accepts Information|Warning|Error (not ParseError). Project settings suppress only WriteHost/no-BOM; never use `-Fix`.
- **MSBuild pipe gotcha (0.1.30)**: `dotnet build ... | Out-Null` can hang because orphaned MSBuild worker nodes keep the stdout pipe open; redirect build output to a log file instead. Verified on `fuzz-repro -All` (five sequential driver builds).

## Profiling toolchain (dev-only, 0.1.19)

- `tools/dev-lib/profile-capture.ps1` wraps `dotnet-trace collect` (SampleProfiler + GC keyword, also emits
  `.speedscope.json`), `dotnet-counters collect` (alloc-rate, gc-heap-size, GC counts),
  `dotnet-gcdump collect`, and `dotnet-dump collect`; artifacts in gitignored `tools/.profile/`.
- `dotnet-dump` pauses the target -> local/manual runs only, never in test gates.
- Global tools not on this shell's PATH -> script resolves `%USERPROFILE%\.dotnet\tools`.
- PerfView 4.0.2 CLI: `/NoGui UserCommand GCStats <trace>` (qualifiers first, command token has
  no dash); produces `.gcStats.html` + per-PID CSV. PerfView is NOT a NuGet global tool and has no
  native Linux build; on Linux it runs via wine only when `wine --version` is detected dynamically,
  otherwise the wrapper emits an unsupported-on-Linux notice and keeps `dotnet-trace`/SpeedScope.
- SpeedScope 1.25.0: `speedscope <trace.speedscope.json>` (local browser), or https://www.speedscope.app.
- Evidence: `docs/project-prompts/0.1.19/capture-report.md`, `analysis.md`.

## BenchmarkDotNet (`dotnet/BenchmarkDotNet`) — 0.15.8 (dev-only, 0.1.20)

- **Used in**: `tools/Benchmarks/CsSshClient.Benchmarks.csproj` (net10.0/Exe, NOT in `.slnx`), refs Core+Ssh+Terminal only (no Avalonia/Desktop startup).
- **Install/pin**: `dotnet add package BenchmarkDotNet --version 0.15.8` — latest stable on nuget.org (0.16.0-preview.1/.2 exist); verified via the flat-container index.
- **Syntax (verified via DeepWiki `dotnet/BenchmarkDotNet` pages 2.2/2.3/4.4 + context7 `/dotnet/benchmarkdotnet`)**:
  - `[MemoryDiagnoser]` + `[SimpleJob(RuntimeMoniker.Net10_0, launchCount: 1, warmupCount: 3, iterationCount: 10)]`. In 0.15.8 `RuntimeMoniker` lives in `BenchmarkDotNet.Jobs` (confirmed by reflecting the pinned assembly); the string-moniker overload seen in master docs is newer.
  - `BenchmarkSwitcher.FromAssembly(...).Run(args)`; run `dotnet run -c Release --project tools/Benchmarks/CsSshClient.Benchmarks.csproj -- --filter '*'`. The `--` separates `dotnet run` args from BDN args; `--list flat` enumerates benchmarks, `--artifacts` relocates output.
  - BDN rejects non-Release builds; default exporters write CSV/HTML/GitHub-Markdown to `BenchmarkDotNet.Artifacts/results` (gitignored globally). Report header carries SDK/CPU/OS.
  - GOTCHA: benchmark classes must be **unsealed** — BDN generates a subclass and rejects `sealed` classes during validation.
- **Suites**: TerminalBridge feed (fake `ISshSession` → `DataReceived` → 512 B slices under lock), XtermEngine parse (CSI/OSC-heavy + 12 committed fuzz crash payloads), CommandLineParser, JsonSessionStorage (2,000-entry `known_hosts.json`).
- **Evidence**: `docs/project-prompts/0.1.20/results.md` — exact command, environment, baseline table. Dev-only; no product code changed.

## Roslynator (`dotnet/roslynator`) — CLI 1.0.1 / Analyzers 5.0.1 (dev-only, 0.1.21)

- **Used in**: root `Directory.Build.props` PackageReference (`PrivateAssets=all`) +
  `.editorconfig` severity scope; wrappers `tools/dev-lib/analyze-cli.ps1` / `tools/dev-lib/format-check.ps1`.
- **Install/pin**: `dotnet tool install -g Roslynator.DotNet.Cli --version 1.0.1`
  (installed 2026-11-24); `Roslynator.Analyzers` 5.0.1 confirmed on the nuget.org
  flat-container index. CLI 1.0.1 needs SDK 8/9/10 and targets Roslyn 5.0.
- **PATH gotcha**: global tools are not on this shell's PATH — `tools/dev-lib/analyze-cli.ps1`
  resolves `%USERPROFILE%\.dotnet\tools\roslynator.exe`.
- **Syntax (official CLI docs + DeepWiki `dotnet/roslynator` + context7 `/dotnet/roslynator`)**:
  - `roslynator analyze <PROJECT|SOLUTION> [--projects <NAME> ...] [--severity-level hidden|info|warning|error] [--include <GLOB>] [--exclude <GLOB>] [--file-log <FILE>] [--file-log-verbosity q|m|n|d|diag] [-o <FILE> [--output-format xml|sarif|gitlab]] [-v <LEVEL>]`. `--projects` accepts MULTIPLE values after ONE flag — repeating the flag is an error. The solution must be built first. The CLI ships no analyzers: package refs or `--analyzer-assemblies` required.
  - `roslynator fix` adds `--fix-scope project|document`, `--max-iterations`, `--batch-size`, `--format`; only on OUR code, never `XtermEngine/`.
  - Exit codes: 0 = no diagnostics, 1 = diagnostics found (including hidden ones in excluded scopes), 2 = error/canceled. `tools/dev-lib/analyze-cli.ps1 -Mode Gate` therefore gates on `warning|error` severity lines in the file log.
- **Config**: build-time severity MUST be `.editorconfig` (`dotnet_analyzer_diagnostic.category-roslynator.severity`, `dotnet_diagnostic.<ID>.severity`; values default|none|silent|suggestion|warning|error). `.roslynatorconfig` is VS/VS Code extension-only. The CLI does not honour section-scoped exclusions exactly like MSBuild: hidden vendor diagnostics still appear in CLI logs, while the build gate stays clean.
- **Evidence**: `docs/project-prompts/0.1.21/analysis-triage.md`, `docs/todo/todo-static-analysis.md`.

## dotnet format (SDK-integrated 10.0.404, dev-only, 0.1.21)

- **Used in**: `tools/dev-lib/format-check.ps1` — check-only gate on OUR code (Core/Ssh/Desktop
  plus four hand-written Terminal files), explicit `--exclude` for `XtermEngine/`.
- **Syntax (DeepWiki `dotnet/format`)**: `dotnet format [<PROJECT|SOLUTION>] [--verify-no-changes] [--severity info|warn|error] [--include <paths...>] [--exclude <paths...>] [--verbosity q|m|n|d|diag]`; subcommands `whitespace|style|analyzers` (root = all three). Folder paths in include/exclude must end with a separator; globbing supported; do not enable `--include-generated`.
- `--verify-no-changes` sets `ChangesAreErrors=true`, `SaveFormattedFiles=false`
  (no source rewrites); exit 0 = clean, 2 = would-change, 1/3/4 = tool failure.
  `--report`/`--binarylog` still write files.
- **Vendor policy**: never run a repo-wide fix/sweep; `XtermEngine/` stays pristine
  (upstream @ 1bed529).
- **Evidence**: `docs/project-prompts/0.1.21/format-report.md`.

## Pandoc (`jgm/pandoc`) — 3.14 (dev-only, format conversion)

- **Used in**: converting PerfView `*.gcStats.html` output to Markdown for docs/reports;
  general HTML/Markdown/JSON/text conversion.
- **Install**: winget `JohnMacFarlane.Pandoc` 3.14 (user-installed 2026-11-24); DeepWiki
  repo `jgm/pandoc`. License GPL-2.0.
- **Syntax (verified via DeepWiki)**: `pandoc -f html -t markdown --extract-media=media <in.html> -o <out.md>`.
  Conversions can be lossy; complex tables may not map cleanly.
- **Rule**: use this instead of hand-editing generated HTML reports.

## .NET SDK / toolchain

- .NET 10 SDK, `net10.0`, `TreatWarningsAsErrors=true` (from `Directory.Build.props`); Terminal project
  overrides to `false` for vendor noise.
- Build: `dotnet build CsSshClient.slnx -c Debug`.
- Tests: `dotnet test CsSshClient.slnx --no-build`.
- No CI/linter/formatter/codegen config; build + tests are the only gates.

## External-tool config (0.1.40, dev tooling only)

Machine-specific tool paths (procdump and future helpers) are never hard-coded
and never committed:

- `tools/tools-config.json` - committed schema `{ "version": 1, "tools": {} }`.
  Add entries only when a path is valid for every checkout (usually none).
- `tools/tools-config.local.json` - gitignored per-machine override, same
  schema, wins per tool over the committed file.

Entry schema: `tools.<name>.path` (string, absolute or repo-relative),
optional `tools.<name>.args` (string array prepended to the invocation),
optional `tools.<name>.env` (object of extra environment variables). Unknown
tool names and unknown top-level keys are ignored; a `version` other than `1`
fails fast with the offending file path. Missing files mean "empty config".

Resolution (`tools/dev-lib/_common.ps1` `Resolve-ExternalTool`), first existing
hit wins and is reported as `Source`:

1. `-ExplicitPath <p>` parameter
2. environment variable (`-EnvVar <name>`, e.g. `CSSH_PROCDUMP_PATH`)
3. `tools-config.local.json`
4. `tools-config.json`
5. `Get-Command <name>` on `PATH`

`Resolve-ExternalTool -DryRun` prints every candidate with `exists`/`missing`
and the chosen path, so a config can be diagnosed without launching anything.
`Get-ToolsConfig` caches the merged result per process (`Clear-ToolsConfigCache`
forces a re-read). Validation is lazy (`Test-Path` at use time), so a dead
entry cannot break unrelated commands. The application itself does not read
these files in 0.1.40 (no external-tool consumer); see
`docs/todo/todo-debug.md`.

## Onboarding checklist for future references

- [ ] Add row to inventory table (name, kind, version/commit, license, where used, upstream).
- [ ] Add detailed section (identity, used-in, APIs, gotchas) — link upstream DeepWiki repo if available.
- [ ] Update `README.md` technology table if user-facing.
- [ ] Update `AGENTS.md` current-state if it changes a version or capability.
- [ ] Add to `.opencode/instructions/references.md` quick index.
- [ ] If vendored: record commit, license file location, and the "keep pristine" compile settings.
- [ ] If dev-only: mark clearly as not shipped and not in slnx.
- [ ] Run build + tests to confirm no breakage.
- [ ] Persist findings to Serena memory when available.

## Cross-references

- Architecture & boundaries: `.opencode/instructions/architecture.md`, `docs/project-prompts/0.1.0/00-...`.
- Threading: `.opencode/instructions/threading.md`.
- Build/test: `.opencode/instructions/build-and-test.md`.
- Documentation rules: `.opencode/instructions/documentation.md`.
- SSH.NET verification: `docs/project-prompts/0.1.1/sshnet-verification.md`, `ssh-checklist-annotated.md`.
- Terminal compatibility: `docs/terminal-compatibility.md`.
- Gap registers: `docs/todo/todo-*.md`.

## Developer command orchestrator (0.1.22)

- 	ools/dev.ps1 - unified entry point (uild, uzz, profile, ench, nalyze, ormat, clean, 	est); forwards to existing wrappers.
- 	ools/test-groups.json - logical test group manifest.
- root justfile - optional human-facing wrapper; just 1.59.0 via winget.

