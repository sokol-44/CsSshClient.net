# Using C#sshClient.net (v0.2.0)

C#sshClient.net is a lightweight, PuTTY-inspired SSH terminal client for Windows,
Linux, and macOS. One window, flat session tabs, saved connection profiles.
No docking layouts, full SFTP browser, or credential vault.

## Installation & launch

Requirements: .NET 10 SDK (to build from source).

```powershell
dotnet build CsSshClient.slnx -c Release
dotnet run --project src/CsSshClient.Desktop -c Release
```

The executable is `src/CsSshClient.Desktop/bin/Release/net10.0/CsSshClient.Desktop.exe`
(no `.exe` suffix on Linux/macOS).

### Command line

OpenSSH-style switches for the implemented features (current version: 0.2.0):

```
CsSshClient [options] [user@]host
  -l <user>        login name
  -p <port>        TCP port (default 22)
  -i <keyfile>     OpenSSH or PuTTY .ppk identity file (repeatable, offered in order)
  -c <ciphers>     comma-separated cipher preference list (e.g. aes256-ctr,aes128-ctr)
  -L [bind:]l:h:hport  local port forward (repeatable)
  -R [bind:]l:h:hport  remote port forward (repeatable)
  -D [bind:]lport  dynamic (SOCKS) forward (repeatable)
  -g               gateway ports: allow non-loopback binds
  -o <Key=Value>   HostName, Port, User, IdentityFile, IdentitiesOnly=yes|no,
                   Ciphers, KexAlgorithms, MACs, HostKeyAlgorithms,
                   ExitOnForwardFailure=yes|no, Proxy=None|Socks4|Socks5|Http,
                   ProxyHost=<host>, ProxyPort=<1-65535>, ProxyUser=<user>,
                   Compression=none, StrictHostKeyChecking=ask|accept-new,
                   IdentityAgent=none|SSH_AUTH_SOCK|<pipe path>,
                   KeepAlive=<0-3600 s>, ConnectTimeout=<1-3600 s>, ProxyJump=...
                   (repeatable; later wins)
  -v / -vv / -vvv  debug verbosity (stderr + diagnostics window)
  -V               print version and exit
  -h, --help       print this usage and exit 0 (wins over other switches)
  --no-tabs        single connection: hide tab strip; disconnect returns to the form
  --foreground     attach to the launching console; implies -v (0.1.40)
  --log-file[=<path>]  append a persistent session log (0.1.40)
  --crash-dump[=off|managed|native|managed+native]  crash dump mode (default: managed when bare)
  --dump-dir <path>              override diagnostics dump directory
  --watchdog-timeout=<1-3600 s>  dump + exit on deadline (exit 10; 0 disables)
  --test-crash=<ui|bg|task>  dev only: force a crash to verify the dump path
```

- With both host and user present, the app opens an auto-connecting tab;
  host-only pre-fills the Quick Connect form. No arguments → normal GUI.
- `--no-tabs` is long-only (no short alias). It hides the tab strip and keeps
  exactly one form/terminal: disconnecting returns to the Quick Connect form,
  never quits the app. Closing the window still exits.
- Explicit flags override `-o` values; `user@host` overrides `-o User=`.
- Unsupported switches (`-A -b -f -N -s -T -t`, remote commands after the
  host) **fail with exit code 2** and an explanatory message — they are never
  silently ignored. See `../Temporary-todo/CsSshClient.net-todo/todo-command-line.md`.

#### Switches

- `-l <user>` — login name.
- `-p <port>` — TCP port (default 22).
- `-i <keyfile>` — OpenSSH or PuTTY `.ppk` (v2/v3) identity file; repeat to
  offer several keys in the given order (0.1.33).
- `-c <ciphers>` — comma-separated cipher preference list
  (e.g. `aes256-ctr,aes128-ctr`).
- `-o <Key=Value>` — connection options, repeatable, later wins:
  - `HostName`, `Port`, `User`
  - `IdentityFile` (repeatable key path), `IdentitiesOnly` (`yes|no`)
  - `Ciphers`, `KexAlgorithms`, `MACs`, `HostKeyAlgorithms` (ordered algorithm preferences)
  - `Compression` (`none|zlib@openssh.com|zlib`, default `none`; 0.1.17)
  - `StrictHostKeyChecking` (`ask|accept-new`, `no` rejected — TOFU security)
  - `IdentityAgent` (`none|SSH_AUTH_SOCK|<pipe path>`)
  - `KeepAlive` (`0-3600` s, default 15, 0 = off)
  - `ConnectTimeout` (`1-3600` s, default 10)
  - `Answerback` (string returned to host on ENQ, 0.1.8)
- `-v / -vv / -vvv` — debug verbosity (stderr + diagnostics window).
- `-V` — print version and exit.
- `--no-tabs` — single-connection mode (long-only; 0.1.36).
- `--watchdog-timeout=<1-3600 s>` - dump current state and exit when the
  process overruns the configured deadline (exit code `10`). `0`/absent disables.
  Currently applied as a startup watchdog; close-phase watchdog parity is tracked
  by 1204 closure (0.2.13). Invalid values exit `2`. Diagnostic only - never
  stored in `sessions.json`.
- `--crash-dump[=off|managed|native|managed+native]` - crash-dump mode.
  `managed` writes a managed text dump on the fatal crash path (implemented).
  `native` is external/readiness/opt-in (WER/procdump/createdump or platform
  tooling); no in-process MiniDumpWriteDump helper is implemented. `managed+native`
  enables both. `--crash-dump` (bare) means `managed`.
- `--dump-dir <path>` - override diagnostics dump directory for this run.
- `--foreground` - attach to the launching console and keep it open for
  diagnostics; implies `-v` (level 1). Console output is Windows-only; see
  the diagnostics section below (0.1.40).
- `--log-file[=<path>]` - append a persistent session log (0.1.40); bare
  `--log-file` writes `tools/.dumps/session-<timestamp>-<pid>.log` in a repo
  checkout (installed builds: `%LOCALAPPDATA%\CsSshClient\dumps`).
- `--test-crash=<ui|bg|task>` - **dev/diagnostic only**: force a synthetic
  crash to verify the dump path (0.1.40); implies `--crash-dump` and
  `--log-file`, never persisted.

#### Hang / crash diagnostics (0.1.38, 0.2.6)

A running instance can be asked to dump its state and exit **before** any
force-kill:

- Windows: dev wrappers set the named event
  `Global\CsSshClient_DumpAndExit` (e.g. in PowerShell:
  `[System.Threading.EventWaitHandle]::OpenExisting('Global\CsSshClient_DumpAndExit').Set()`).
- Unix: `kill -USR1 <pid>`; the handler only flags the request, the dump is
  written off the signal handler and the process then shuts down.

Dump/log location precedence (0.2.6):
- config override (`diagnostics.dumpDirectory` / `diagnostics.logDirectory`, or
  `--dump-dir` for dump dir) > dev/repo `tools/.dumps` (when repo root is
  detected) > OS user-state dir (`%LOCALAPPDATA%\CsSshClient\dumps|logs` on
  Windows; `$XDG_STATE_HOME/CsSshClient/...` or `~/.local/state/CsSshClient/...`
  on Linux). Packaged/end-user builds never use `tools/.dumps`.

Config (0.2.6, same schema): dev reads `tools/tools-config.json` +
`tools/tools-config.local.json`; production reads
`%LOCALAPPDATA%\CsSshClient\tools-config.json`. Precedence: CLI args > env vars
> local config > context config > built-in safe defaults. Diagnostics keys live
under `diagnostics` (`logDirectory`, `dumpDirectory`, log/dump limits & retention,
`ringBufferLines`, `exportDefaultIncludeNativeDumps`, `watchdogTimeoutSeconds`,
`crashDumpMode`).

Every dump is also copied byte-for-byte to `dump-latest.txt`.
SIGKILL/SIGSTOP cannot be caught; the same bounded signal -> wait -> verify-exit
-> force-kill order is used by `dev.ps1 build` and `dev.ps1 rig`.

#### Crash diagnostics: dumps, log, bundle, `--test-crash` (0.1.40, 0.2.6)

The GUI is a Windows-subsystem (`WinExe`) binary, so a shell does not wait for
it and its `stdout`/`stderr` are invisible by default. Run it through
`Start-Process -Wait` (or `cmd /c start /wait`) when you need the output and
the exit code:

```powershell
$exe = "src/CsSshClient.Desktop/bin/Debug/net10.0/CsSshClient.Desktop.exe"
Start-Process -FilePath $exe -ArgumentList "--foreground","--test-crash=bg" -Wait -PassThru
```

- `--foreground` attaches the process to the console it was launched from
  (Windows only; no-op on Unix where the console is inherited anyway) and
  raises diagnostics to level 1. Close the window yourself when testing
  `--test-crash=ui`.
- `--log-file` (implied by `--foreground` and `--test-crash`) writes every
  diagnostic event to a file, even with diagnostics off:
  `<utc:O> debug<level>: <message>`, one flushed line per event. The same file
  receives Avalonia `Trace` output.
- Dump contents: reason, `stage=` (last UI action such as `tabs.select:...`,
  `connect.start:user@host:port`, `terminal.attach`), exception type/message
  and stack, inner exceptions, pid, version, RID/OS/architecture, uptime,
  memory and GC counters, thread-pool state, command line, then the last
  `DebugLog` ring lines. URL userinfo and password/passphrase/agent values are
  redacted.
- Hooked sources: AppDomain unhandled exceptions (`crash`), unobserved tasks
  (`task`, at most one dump per 10 s; the rest are counted), Avalonia
  dispatcher exceptions (`ui`, marked handled so the session survives) and
  process exit (a log marker). Native faults (access violations in Skia,
  graphics drivers) never reach managed handlers - see the native capture
  recipes below.

**Diagnostic bundle export (0.2.6):** Diagnostics window (**Ctrl+Shift+D** /
**?** button) -> **Export Diagnostic Bundle...** (or "Open diagnostics folder").
The zip contains `manifest.json` (v1, hashes/sizes/timestamps, effective safe
diagnostics config), `snapshot.json` (safe runtime/session state), `ring-buffer-tail.log`,
`logs/*`, and `dumps/dump-*.txt`. Native dumps (`.dmp`/`coredump*`) are included
only when explicitly opted in and carry a sensitive-memory warning. Text entries
are re-sanitized on export; host/user identifiers are anonymized in manifest/snapshot.

**Privacy:** never include passwords/passphrases/private keys/agent material/SSH
channel payloads/terminal buffer contents. Native memory dumps may contain
process-memory secrets; opt-in only and share only with trusted parties.

Verify each hook end-to-end (dev only; every run writes one dump + one log):

```powershell
$exe = "src/CsSshClient.Desktop/bin/Debug/net10.0/CsSshClient.Desktop.exe"
# UI thread: dump is written, the app keeps running - close the window.
Start-Process -FilePath $exe -ArgumentList "--foreground","--test-crash=ui"
# Background thread: dump is written, then the process terminates.
Start-Process -FilePath $exe -ArgumentList "--foreground","--test-crash=bg" -Wait -PassThru
# Unobserved task: dump is written, the app keeps running.
Start-Process -FilePath $exe -ArgumentList "--foreground","--test-crash=task"
```

Native faults (access violations in Skia or graphics drivers) never reach
managed handlers, so the last `session-*.log` line is the only in-app evidence.
Capture a native dump with an external collector:

```powershell
# procdump: dev wrapper resolves the path from tools/tools-config.local.json.
pwsh -NoProfile -File tools/dev.ps1 dump-capture
# Or directly (full memory, unhandled exceptions only):
procdump64.exe -ma -e -n 1 -x tools\.dumps CsSshClient.Desktop.exe --foreground --test-crash=bg
```

Windows Error Reporting `LocalDumps` works too (per-image key so other apps
keep their defaults; `DumpFolder`/`DumpType`/`DumpCount` are **HKLM-only** and
require an elevated shell, HKCU is not supported):

```powershell
reg add "HKLM\SOFTWARE\Microsoft\Windows\Windows Error Reporting\LocalDumps\CsSshClient.Desktop.exe" /v DumpFolder /t REG_EXPAND_SZ /d "C:\path\to\dumps" /f
reg add "HKLM\SOFTWARE\Microsoft\Windows\Windows Error Reporting\LocalDumps\CsSshClient.Desktop.exe" /v DumpType /t REG_DWORD /d 2 /f
reg add "HKLM\SOFTWARE\Microsoft\Windows\Windows Error Reporting\LocalDumps\CsSshClient.Desktop.exe" /v DumpCount /t REG_DWORD /d 10 /f
```

`dev.ps1 dump-capture -ApplyWer` / `-RemoveWer` apply or delete that key after
printing the commands. Full-memory dumps are large (hundreds of MB) and stay in
the gitignored dump directory; nothing is uploaded.

#### Exit codes

- `0` - success, `-V`, or `-h`/`--help` (usage printed, no GUI started).
- `2` - usage error (unsupported switch, trailing arguments, invalid
  `--test-crash`/`--log-file`/`--watchdog-timeout`/`--crash-dump`/`--dump-dir` value).
- `10` - watchdog timeout (diagnostic mode).
- `11` - crash/dump-triggered fatal path.
## Connecting

The start screen is the Quick Connect form:

1. **Session name** (optional) — display name for a saved profile.
2. **Host name (or IP address)** and **Port** (default 22, range 1–65535).
3. **Username** — remote login user.
4. **Private key file** (optional) — path to an OpenSSH private key or PuTTY
   `.ppk` (v2 and v3, including Argon2-encrypted v3). Use **Browse…** or type the
   path. If the key is passphrase-protected, you are prompted at connect time.
5. **Font face** - Inconsolata (default since 0.1.37), JetBrains Mono, Source
   Code Pro or Fixedsys Excelsior (0.1.39). All four are bundled (three SIL OFL
   1.1 faces plus the public-domain/CC0 Fixedsys Excelsior; no system font
   install needed). Profiles saved with an older/system font chain are shown as
   Inconsolata; there is no "System default" combo entry any more.
6. **Font size** (10-28) for the terminal.

Every field starts with a usable value (Port `22`, Font size `14`, font face
`Inconsolata`). Selecting a saved session fills the form and backfills missing or
out-of-range values with those defaults without rewriting the stored profile.
Clearing **Port** or **Font size** is allowed while editing; the inline error
appears only when you press **Connect** or **Save Session**, never while typing.

Click **Connect** (or press Enter) to open the session in a new tab. Click
**Save Session** to store the profile without connecting.

**Advanced options…** opens a dialog for compression (on by default for new
profiles via `zlib@openssh.com`), keepalives (on = 15 s, off = 0), proxy type /
host / port / user, ProxyJump, and local / remote / dynamic forward rows.
Specs use the same grammar as `-L`/`-R`/`-D` and are validated before Apply.
Only non-secret fields are saved; the proxy password is still prompted at
connect time.

### Compression (0.1.17)

`-o Compression=<none|zlib@openssh.com|zlib>` selects the SSH transport
compression algorithm (default `none`; `zlib@openssh.com` is preferred by OpenSSH
servers). Applies per connection; persisted with the saved profile.

### Algorithm preferences & multiple identities (0.1.33)

`-o KexAlgorithms=`, `-o MACs=` and `-o HostKeyAlgorithms=` take comma-separated
ordered lists (like `-c`/`-o Ciphers=`). Preferred names are moved to the front
of SSH.NET's supported list; the remaining algorithms keep their library order.
Unknown names are rejected **before** connecting (exit 2), never silently
ignored. Empty/default lists keep the security-reviewed library order. The
negotiated KEX, host key, cipher and MAC appear in the diagnostics window at
`-vv` level.

Repeat `-i` (or use `-o IdentityFile=`) to offer multiple private keys in the
given order. Agent keys are still tried first unless `-o IdentitiesOnly=yes`.
All identity lists are non-secret metadata; passphrases are prompted at connect
time and never persisted.

### Port forwarding, proxy & ProxyJump (0.1.34)

`-L`/`-R` take `[bind:]port:host:hostport`; `-D` takes `[bind:]port` (SOCKS).
Repeat the switches for several tunnels; specs are started in declaration order
(local, remote, dynamic). An empty bind listens on loopback only; `-g` opts into
`0.0.0.0` (server policy still applies). Listen port `0` lets the OS assign a
port — the effective port appears in the diagnostics window and `sessions.json`.
`-o ExitOnForwardFailure=yes` aborts the connection if a tunnel cannot start.
Tunnels are stopped before the SSH client is disposed, including on disconnect.

`-o Proxy=Socks4|Socks5|Http` with `ProxyHost`, `ProxyPort` and optional
`ProxyUser` connects through a proxy. The proxy password is requested via the
masked secret prompt at connect time and is **never** stored in `sessions.json`,
passed on the command line, or written to diagnostics.

`-o ProxyJump=[user@]host[:port]` (comma-separated, max 3 hops) connects through
jump hosts. Each hop gets its own host-key (TOFU) decision and authentication;
destination-only settings are not applied to hops. Live two-hop rig validation
is still pending — see `../Temporary-todo/CsSshClient.net-todo/todo-proxyjump.md`. IPv6 hop literals,
`-A`/`-X`, ProxyCommand and more than three hops are not supported.

### File transfer panel — SFTP & SCP (0.1.35)

The status-bar **SFTP** button opens a flat transfer panel on the active tab.
It is a one-directory panel, not a file browser: no tree, drag-drop, wildcards,
remote editing or credential vault. It uses SSH.NET's `SftpClient`/`ScpClient`
over the same authenticated connection as the terminal, with the same TOFU
host-key decision. No CLI switch is involved (`-s` remains unsupported).

- **List** fills the grid from `ListDirectory(RemotePath)`. Selecting a row
  pre-fills the remote file name.
- **SFTP Upload/Download** stream the file at `LocalPath`; upload targets
  `RemotePath` + the local file name, download writes to `LocalPath`.
- **SCP Upload/Download** use the explicit remote file name (SCP has no listing).
  Remote paths are shell-quoted by SSH.NET (`RemotePathTransformation.ShellQuote`)
  so a crafted path cannot inject remote commands.
- **New Folder** creates a directory; **Delete** removes the selected row
  (file or directory). **Cancel** aborts the in-flight operation.
- Transfer progress is marshalled to the UI thread; `transferTimeoutSeconds`
  (default 30 s) and `transferBufferSize` (default 32768 B) are non-secret
  `sessions.json` fields on the profile. A finite timeout keeps the UI from
  hanging; closing the tab cancels the operation and disposes both clients.
- Credentials are never persisted. The panel logs paths and byte counts only.

### Answerback / ENQ (0.1.8)

`-o Answerback=<string>` sets the string returned to the host on
<Esc>ENQ</Esc> (0x05). Empty (default) means ENQ is ignored.

### Saved sessions

The left pane lists saved profiles (name + username).

- **Double-click** a profile to connect.
- **Single-click** loads it into the form for editing; **Save Session** updates it.
- **Right-click → Delete** removes a profile.

Only non-secret metadata is stored (host, port, username, key *path*, font
settings, scrollback size). Passwords and passphrases are **never** saved; you
are prompted on every connection.

## Authentication

- **Private key** — if a key path is set, key authentication is tried first.
  Passphrase-protected keys open a masked prompt; a wrong passphrase re-prompts.
- **Password** — if no key is configured (or the server refuses the key), a
  password prompt appears. The input is masked and held only for the connection.
- **Host key (first connection)** — a dialog shows the server's key fingerprint
  (SHA256). Choices:
  - **Accept and save** — trust this key permanently (Trust-On-First-Use).
  - **Accept once** — connect without saving.
  - **Reject** — abort.
  If a saved host later presents a *different* key, a red **key mismatch (possible
  MITM)** warning appears; only Reject or Accept-once are offered. Verify the
  fingerprint out-of-band before accepting.

## Terminal window

Each tab shows the terminal plus a status bar (`user@host:port`, current font
size, connection indicator, **Disconnect** button). On disconnect a banner shows
the reason and a **Reconnect** button.

### Search (0.1.6)

**Ctrl+Shift+F** opens a search bar covering scrollback + the visible screen
(case-insensitive). Matches are highlighted (current match in amber); stepping
scrolls a match into view without disturbing the live cursor — output keeps
arriving while you read history. The status shows `n of total`. If new output
arrives, the next step re-runs the search transparently.

### Font zoom (0.1.6)

**Ctrl+= / Ctrl+-** step the font size (6–72 pt); **Ctrl+0** resets to the
profile's saved size. The grid re-measures and the remote PTY is resized
(SIGWINCH) automatically. For saved sessions the zoomed size is persisted to
the profile; the status bar shows the current size.

### Connection tuning & auto-reconnect (0.1.6)

- **KeepAlive** (profile / `-o KeepAlive=<s>`, default 15, 0 = off): SSH
  keepalives prevent NAT/firewall idle drops on quiet sessions.
- **ConnectTimeout** (profile / `-o ConnectTimeout=<s>`, default 10, 1–3600):
  how long a connect attempt may take before failing.
- **AutoReconnect** (profile flag, default off): after a *transport drop* the
  client retries with exponential backoff (1 s, 2 s, 4 s … cap 30 s), showing a
  countdown banner with a **Cancel** button. Authentication failures and
  host-key mismatches are **never** auto-reconnected — trust decisions stay
  manual.

### Colors & remote clipboard (0.1.7)

The terminal honors xterm color-manipulation OSC sequences:

- **OSC 4 / 104** — set/reset the 256-color palette (`rgb:R/G/B` with 1–4 hex
  digits per channel, or `#RGB`/`#RRGGBB`/`#RRRRGGGGBBBB`). Queries (`?`) are
  answered. X11 color *names* are not supported.
- **OSC 10 / 11 / 12** — default foreground / background / cursor color;
  **110 / 111 / 112** reset them. `reset` (RIS) and DECSTR also restore the
  theme colors.
- **OSC 52 (clipboard)** — security-gated, PuTTY-style:
  - **Write is DENIED by default**: a remote program cannot overwrite your
    clipboard. Each denied attempt logs one `debug1:` line (visible in the
    diagnostics window / `-v`). Opt in per profile with `AllowOsc52Write=true`
    in `sessions.json`.
  - **Read is allowed by default**: remote apps may query the clipboard
    (base64 text). Opt out with `AllowOsc52Read=false`; denied queries get an
    empty answer so apps don't hang.
  - Payloads are capped (~1 MiB decoded) and must be valid base64 + UTF-8.

### Keyboard

| Keys | Action |
| --- | --- |
| Ctrl+Shift+C | Copy selection to clipboard |
| Ctrl+Shift+V | Paste clipboard into the session |
| Ctrl+Shift+F | Toggle scrollback search bar (0.1.6) |
| Enter / Shift+Enter (in search bar) | Next / previous match (wrap-around) |
| Esc (in search bar) | Close search, return focus to the terminal |
| Ctrl+= / Ctrl+- | Zoom font in / out (6–72 pt, 0.1.6) |
| Ctrl+0 | Reset font size to the profile value |
| Ctrl+Shift+T | New connection tab |
| Ctrl+Shift+W | Close current tab |
| Ctrl+Tab / Ctrl+Shift+Tab | Next / previous tab |
| Ctrl+C | Interrupt remote process (sent to server, not copy) |

All other keys (arrows, function keys, Ctrl/Alt combinations, keypad) are mapped
to standard VT100/xterm sequences, including application cursor/keypad modes
used by vim, htop, etc.

### Mouse

- **Drag** to select text; selection is copied with Ctrl+Shift+C or the
  right-click menu.
- **Right-click** opens the context menu (Copy / Paste / Clear Scrollback).
  With an active selection, right-click pastes instead.
- **Wheel** scrolls the scrollback (default 5000 lines per profile). When a
  full-screen app (vim/htop/tmux) enables mouse reporting, wheel events are
  forwarded to the app; hold **Shift** to scroll locally instead.
- Clicks/drags are forwarded to mouse-aware remote applications.

### Tabs

Flat tab strip across the top; **+** opens a new Quick Connect tab, **✕** closes
a tab (disconnecting its session). Terminal state, scrollback, and size are
per-tab; resizing the window resizes the remote PTY (SIGWINCH) automatically.

## SSH agent (Windows OpenSSH compatible)

Keys held by an ssh-agent are offered **first**, before the key file and
password prompts (OpenSSH behavior). Supported agents: the Windows OpenSSH
`ssh-agent` service and any compatible agent on the same protocol —
KeeAgent/KeePass, 1Password (pipe mode), etc.

- **Endpoint**: `SSH_AUTH_SOCK` wins when set (a `\\.\pipe\…` path); otherwise
  the default pipe `\\.\pipe\openssh-ssh-agent` is used. Cygwin/MSYS socket
  paths are rejected with guidance (they are not Windows-compatible).
- **Opt out / override**: `-o IdentityAgent=none` disables agent auth for the
  connection; `-o IdentityAgent=\\.\pipe\my-agent` picks a specific pipe.
  The choice is saved with the session profile.
- **No agent running?** Nothing breaks: the client logs one diagnostic line
  (`Get-Service ssh-agent` hint) and falls back to key file / password.
- **Key management stays with the agent**: load keys with `ssh-add`
  (`C:\Windows\System32\OpenSSH\ssh-add.exe`) or your agent's UI. The client
  only lists and signs — it never adds, removes, or sees private key material.
- Agents that confirm each use (e.g. KeeAgent) show their own dialog; if it
  is not answered within 5 seconds the agent offer fails and the next auth
  method is tried.
- Agent **forwarding** (`-A`) is not supported (see `../Temporary-todo/CsSshClient.net-todo/todo-agents.md`).

## Dialogs

- **Host key (TOFU)**: Accept and save / Accept once / Reject; a saved-host key
  mismatch raises a red **key mismatch (possible MITM)** warning; decisions stay
  manual.
- **Secret prompt**: masked password / passphrase, per-connection, never persisted.
- **Information / About** (**🛈** toolbar button): application name, short
  description, author, version (`v<Version>` tag), build number/date and the
  GitHub URL. Fields that cannot be read are omitted; the link opens in the
  system browser.

## Diagnostics (debug/verbose logging)

Open the diagnostics window with **Ctrl+Shift+D** or the **⚕** toolbar button
(PuTTY Event Log equivalent). The adjacent **🛈** button opens Information/About.
Diagnostics shows SSH connection lifecycle events:
version banners, key exchange, host-key verification decisions, authentication
steps, PTY/resize requests, and disconnect reasons.

- **Two tabs**: **Log** (above) and **Connection** — read-only configured
  session settings (host, auth policy, compression/keepalive, proxy and forward
  specs). Negotiated algorithms and live bound ports are not exposed by the SSH
  layer and are omitted; the Connection tab is hidden when no terminal is open.
- **Level selector**: Off / 1 — Basic / 2 — Detailed / 3 — Trace
  (OpenSSH `-v`/`-vv`/`-vvv` equivalents). Lines are prefixed `debug1:` …
  `debug3:`. The window keeps the newest 5000 lines; **Clear** empties it,
  **Auto-scroll** follows the newest line.
- **Startup enable**: `-v`/`-vv`/`-vvv` on the command line, or the environment
  variable `LIGHTSSH_DEBUG=1|2|3` (CLI wins). Lines also go to stderr with the
  same prefixes. Invalid env values are ignored (logging stays off).
- **Persistent log (0.1.40)**: `--log-file[=<path>]` appends the same events to
  a file even when diagnostics are Off (implied by `--foreground` and
  `--test-crash`), one flushed `<utc:O> debug<level>: <message>` line per event,
  plus Avalonia `Trace` output. Bare `--log-file` writes
  `session-<timestamp>-<pid>.log` under the dump directory (see below).
- **Secrets are never logged** at any level: no passwords, passphrases,
  key material, or keyboard-interactive answers.
- Closing the window stops the display but not the stderr/file logging; set the
  level to Off to disable the window/stderr stream (the log file keeps the
  forensic lines by design).

Not covered (SSH.NET library limits / scope): packet-level `SSH_MSG_*` trace,
channel IDs/exit-status, port forwarding, agent enumeration — see
`../Temporary-todo/CsSshClient.net-todo/todo-debug.md`.

## Data files

Stored per-user under the platform application-data directory:

- Windows: `%APPDATA%\CsSshClient\`
- Linux/macOS: `~/.config/CsSshClient/`

| File | Contents |
| --- | --- |
| `sessions.json` | Saved profiles (non-secret metadata only) |
| `known_hosts.json` | Trusted host-key fingerprints (TOFU) |

Both are plain JSON, safe to back up. Deleting `known_hosts.json` resets all
host-key trust (you will be prompted again on next connect).

## Supported environments

Verified against OpenSSH on Debian 13: bash, vim (alternate screen), htop,
tmux (including live resize), vttest, CJK wide characters, 100 000-line output
floods with responsive Ctrl+C (<40 ms).

## Troubleshooting

- **"Connection refused" / timeout** — check host, port, and that sshd is
  reachable (`ssh user@host` from another client).
- **Key rejected** — confirm the public key is in the server's
  `~/.ssh/authorized_keys` and the file permissions are correct. Both OpenSSH
  and `.ppk` v2/v3 formats are accepted directly; no conversion needed.
- **Garbled full-screen apps** — resize the window once to force a redraw;
  the terminal size is synced to the server on every resize.
- **Host key mismatch warning** — treat as a security event. Confirm the new
  fingerprint with the server administrator before accepting.
- **Binary garbage on screen** (e.g. after `cat`-ing a binary file) — the
  terminal treats raw bytes 0x80–0x9F as UTF-8 payload, never as C1 controls
  (xterm-compatible UTF-8 mode); invalid sequences render as . A random
  stream can also switch the DEC character set (`ESC ( …`), making ASCII look
  accented — `reset` or `printf '\033(B\017'` on the remote restores US-ASCII.
  Engine parser diagnostics are off by default; developers can enable them
  via `TerminalOptions.EnableLogging`.

## For developers: fuzzing the hostile-input surfaces

Since 0.1.5 the terminal parser, CLI parser, JSON storage loader, and SSH
agent reply parser are covered by SharpFuzz/libFuzzer campaigns
(`tools/dev-lib/fuzz-campaign.ps1`, `tools/dev-lib/fuzz-all.ps1`,
`tools/dev-lib/fuzz-repro.ps1`; driven by `tools/dev.ps1 fuzz`). Since 0.1.26
there are **5 targets**: `terminal`, `cli`, `json`, `agent`, `sshconfig`
(`tools/CsSshClient.Fuzz/Targets/SshConfigTarget.cs` feeds
`Core.Services.SshConfigParser.Parse` only — no real `~/.ssh/config` IO).

Campaign settings live in JSON (no script edits to change them):
`tools/fuzz-config.json` (`engine`, `defaults`, `instrumentation`, `paths`) and
`tools/fuzz-targets.json` (ordered per-target registry with `enabled`,
`seeds`, `corpus`, `overrides`). libFuzzer has no native options file (only
`-flag=value` / `-dict=FILE` / `-seed_inputs=@FILE`), so the PowerShell wrappers
are the config layer. Precedence: CLI params > per-target overrides > globals
> script defaults; missing/invalid config fails fast (no silent fallback).

`-Seconds N` (default 60) is libFuzzer `-max_total_time=N`: a wall-clock budget
for the fuzzing loop, resolved CLI > per-target `overrides.seconds` > global
`defaults.seconds`. Publish/instrumentation happen before the timer starts, and
a crash stops the run early. Results: stdout `NO FINDINGS`/`FINDINGS`, plus
`tools/.fuzz/runs/<stamp>-<target>/findings-for-agent.md` (`requested_seconds`,
`elapsed_seconds`, `result`, `exit_code`, artifacts) and `campaign.log` in the
same directory. Full explanation: `docs/development/dev-commands.md` (fuzz).

Only project assemblies are instrumented — never SSH.NET/Avalonia/SkiaSharp.
The 0.1.5 campaigns found and fixed 8 vendored-engine bugs (crashes and
count-amplification DoS hangs); every fix has a regression test in
`ParserRobustnessTests`. Details: `docs/project-prompts/0.1.5/fuzz-report.md`,
`docs/project-prompts/0.1.26/`.
Practical effect for users: hostile escape sequences (e.g. `cat` of a
binary, malicious MOTD) can no longer crash or hang the terminal via
huge CSI counts, truncated SGR colors, or cancelled DCS strings.

Fuzz seeds (`tools/fuzz-seeds/`) are byte-exact inputs (`-text` in
`.gitattributes`); corpus grows in gitignored `tools/fuzz-corpus/`.
Dictionary: `tools/fuzz.dict` (`-dict=FILE`); CLI `-o` keys, JSON field
tokens, terminal OSC/SGR tokens and agent keytypes added since 0.1.5.

## For developers: profiling (0.1.19)

`tools/dev-lib/profile-capture.ps1` captures CPU/heap evidence from a running
app during RigProbe flood/urandom stress (dev-only; no UI or test-gate change):

```
pwsh tools/dev-lib/profile-capture.ps1 -Mode all -ProcessName CsSshClient -Seconds 20
pwsh tools/dev-lib/profile-capture.ps1 -Mode trace -ProcessId <pid> -Seconds 12
```

Modes: `trace` (`.nettrace` + SpeedScope JSON), `counters` (allocation rate,
GC heap, GC counts CSV), `gcdump` (heap snapshot), `dump` (manual thread/lock
inspection), `all`. Artifacts land in dated, gitignored `tools/.profile/`
directories. Installed locally: `dotnet-trace`/`counters`/`gcdump`/`dump`
10.0.750501, PerfView 4.0.2 (single-file exe downloaded to `tools/.profile/perfview/`),
SpeedScope 1.25.0 (`bun add -g speedscope`, or https://www.speedscope.app).

Caveats: `dotnet-dump collect` briefly pauses the target - local profiling
only, never inside automated builds/tests. PerfView GCStats CLI syntax:
`PerfView.exe /NoGui UserCommand GCStats <trace>`. Open traces in SpeedScope via
`speedscope <trace.speedscope.json>`. Evidence and findings:
`docs/project-prompts/0.1.19/capture-report.md`, `analysis.md`.

## For developers: unified dev commands (0.1.22)

`tools/dev.ps1` is the single source of truth for developer workflows. Humans may
use the optional `just` wrapper (`just --list`) instead of calling PowerShell
directly. Full command line syntax, switches, explained examples and help forms
are in [`docs/development/dev-commands.md`](development/dev-commands.md);
`pwsh tools/dev.ps1 <command> help` prints the relevant section (incl. rough
wall-clock estimates; the full timing table is in `dev-commands.md`). Command
bodies and standalone tools were moved to `tools/dev-lib/` in 0.1.28.

```powershell
pwsh tools/dev.ps1 build -Config Both
pwsh tools/dev.ps1 fuzz -Target terminal -Seconds 60 -MaxLen 65536
pwsh tools/dev.ps1 profile -Mode all -ProcessId <pid> -Seconds 20
pwsh tools/dev.ps1 bench -Filter '*'
pwsh tools/dev.ps1 analyze -AnalyzeMode Gate
pwsh tools/dev.ps1 format
pwsh tools/dev.ps1 lint
pwsh tools/dev.ps1 agent-env -Format json
pwsh tools/dev.ps1 fuzz-repro -All
pwsh tools/dev.ps1 audit
pwsh tools/dev.ps1 conformance
pwsh tools/dev.ps1 rig -List
pwsh tools/dev.ps1 test -All
pwsh tools/dev.ps1 test -Group terminal-parser
pwsh tools/dev.ps1 clean all -OlderThanDays 7
```

`just` recipes forward to the same script: `just build`, `just test`,
`just test-group terminal-parser`, `just fuzz target=terminal seconds=60`,
`just clean days=7`, `just clean-apply days=7`. Install `just` with
`winget install --id Casey.Just --exact` (1.59.0); the binary may need to be
on `PATH` (copy `just.exe` to a directory already on `PATH` if winget does not
create a shim).

## Line endings policy (0.1.25)

`.gitattributes` declares `* text=auto eol=crlf`: first-party text files use CRLF
in the working tree and LF in the index. Vendored `XtermEngine/`, fuzz byte-exact
inputs (`tools/fuzz-seeds/`, `tools/fuzz-findings/`, `tools/fuzz-corpus/`,
`tests/**/XtermEscapeSequences/`) and binary types are marked `-text`/`binary`
and are never converted.

Install the version-controlled pre-commit hook once per clone:

```powershell
pwsh tools/dev.ps1 install-hooks
```

The hook (`tools/hooks/pre-commit` -> `Normalize-LineEndings.ps1`) converts
bare LF to CRLF in staged first-party text files and re-stages them, so commits
never trigger "LF will be replaced by CRLF" warnings. Run it manually with:

```powershell
pwsh tools/hooks/Normalize-LineEndings.ps1
```


