# Testing & Verification Specification

## 1. Automated CLI Verification Commands
Agents must execute these commands from the repository root after every code change:

```bash
# Full solution build (warnings treated as errors)
dotnet build LightSshClient.slnx -c Debug

# Run all unit tests
dotnet test LightSshClient.slnx --no-build --verbosity normal

```

---

## 2. Unit Test Suites & Required Test Cases

### A. `LightSshClient.Ssh.Tests`

Use xUnit v3 (`xunit.v3.mtp-off` `3.2.2`) to verify key parsing and host verification without requiring a live SSH server. Do not upgrade to xUnit 4.x while `Avalonia.Headless.XUnit` is `12.1.6`; it fails during discovery with `MissingMethodException`.

1. **Key loading (`OpenSshKeyLoadingTests`)**
   SSH.NET `2026.0.1` parses OpenSSH/PEM **and** PuTTY `.ppk` v2/v3 natively (incl. Argon2 KDF) — no custom adapter is needed. The prototype adapter is stashed under `stash/ppk-adapter/` (reference only, superseded).
* **Test 1 (OpenSSH unencrypted):** generated ed25519 key loads via `PrivateKeyFile` (dynamic skip when `ssh-keygen` is absent).
* **Test 2 (OpenSSH encrypted):** loads with the correct passphrase; without one throws `SshPassPhraseNullOrEmptyException` (the prompt-and-retry signal).
* **Test 3 (PPK v3 native):** checked-in WinSCP-generated `.ppk` v3 vector (`TestVectors/ed25519-v3-unencrypted.ppk`) loads natively.
* **Test 4 (Authentication prompts, `AuthenticationPromptBridgeTests`):** password prompts are flagged as secrets, echoed prompts are not, multi-prompt order, cancel → empty answer, no callback → `SshAuthenticationException` (fail closed).


2. **`KnownHostsVerifierTests`**
* **Test 1 (TOFU New Host):** Connecting to an unknown `host:port` invokes the user confirmation callback; accepting persists the SHA-256 fingerprint via `ISessionStorage`.
* **Test 2 (Known Matching Host):** Connecting to a stored `host:port` with a matching fingerprint returns `true` silently without prompting.
* **Test 3 (Host Key Mismatch / MITM):** Connecting to a stored `host:port` with a different fingerprint immediately rejects the connection (`false`) and raises a security warning event.



---

### B. `LightSshClient.Terminal.Tests`

Verify input translation and grid geometry calculations:

1. **`KeyMapperTests` (Mandatory Escape Sequence Matrix)**
Assert that `KeyMapper.MapKey(...)` produces the exact byte sequences below:
| Input Key + Modifiers | Normal Cursor Mode (`DECCKM` off) | Application Cursor Mode (`DECCKM` on) |
| --- | --- | --- |
| `Up` | `0x1B 0x5B 0x41` (`\e[A`) | `0x1B 0x4F 0x41` (`\eOA`) |
| `Down` | `0x1B 0x5B 0x42` (`\e[B`) | `0x1B 0x4F 0x42` (`\eOB`) |
| `Right` | `0x1B 0x5B 0x43` (`\e[C`) | `0x1B 0x4F 0x43` (`\eOC`) |
| `Left` | `0x1B 0x5B 0x44` (`\e[D`) | `0x1B 0x4F 0x44` (`\eOD`) |
| `Home` | `0x1B 0x5B 0x48` (`\e[H`) | `0x1B 0x4F 0x48` (`\eOH`) |
| `End` | `0x1B 0x5B 0x46` (`\e[F`) | `0x1B 0x4F 0x46` (`\eOF`) |
| `Ctrl + C` (no text selection) | `0x03` (`ETX` / `SIGINT`) | `0x03` (`ETX` / `SIGINT`) |
| `Ctrl + D` | `0x04` (`EOT`) | `0x04` (`EOT`) |
| `Ctrl + L` | `0x0C` (`FF`) | `0x0C` (`FF`) |
| `F1` – `F4` | `\eOP`, `\eOQ`, `\eOR`, `\eOS` | `\eOP`, `\eOQ`, `\eOR`, `\eOS` |
| `F5` – `F12` | `\e[15~`, `\e[17~`, `\e[18~`, `\e[19~`, `\e[20~`, `\e[21~`, `\e[23~`, `\e[24~` | Same as Normal |
| `Backspace` | `0x7F` (`DEL`) | `0x7F` (`DEL`) |
| `Alt + <char>` | `0x1B` followed by UTF-8 `<char>` | `0x1B` followed by UTF-8 `<char>` |


2. **`TerminalGridGeometryTests`**
* Given a viewport of `800x600` px, DPI scale `1.25`, and monospace glyph cell `9.6x19.2` px, verify `CalculateGridDimensions()` returns exact integer `Columns` and `Rows` without off-by-one overflow.



---

## 3. End-to-End Acceptance Criteria (Release 1.0)

Before declaring Milestone 5 complete, verify all functional behaviors against a local or containerized OpenSSH server.

**Provided test server:** `192.168.0.12:22`, user `testssh`, password `testssh`.
- Auth: server offers `publickey,password` (no keyboard-interactive) — exercises `PromptPasswordAuthenticationMethod`.
- Login shell is **`/usr/bin/vttest`** (changed from `/bin/false` on 2026-11-22): connecting immediately launches the VT100/VT220/VT520/xterm compatibility test suite — use it for Milestone 3/5 terminal-emulation verification (cursor movement, screen features, character sets, double-sized chars, color/BCE, keyboard reports). Docs: https://invisible-island.net/vttest/vttest.html and https://xterm.dev/manpage-vttest/. vttest is interactive and menu-driven; exiting it ends the session.
- Host key (TOFU anchor observed): `ssh-ed25519 SHA256:8venokV7E8CDjMB5u/poD7TcJKgfOtgekJ2fvqcSnhc`.
- Verified live (2026-11-22): connect → Debian 13 login banner → **vttest 2.7 (20241208)** main menu. Initial burst ≈1.2 KB with DEC private-mode resets (`?1l ?3l ?4l ?5l ?6l ?7h ?8l ?40h ?45l`), scroll-region reset, SGR reset, charset select, `ED` clear, absolute cursor positioning — the Milestone 3 renderer must handle these on the first screen.

### Recommended host-side tooling (proposed 2026-11-22, not yet installed)
- **Second user `testbash` with `/bin/bash`** — `testssh` stays the vttest rig; normal shell/resize/scrollback tests need a real shell.
- TUI torture tests: `vim htop tmux mc nano` — tmux is the hardest (alt screen, SGR mouse 1006, bracketed paste, focus events, nested resize); mc exercises DEC Special Graphics charset.
- Input ground truth: `kbd` (`showkey -a`) or `cat -v` — verify KeyMapper byte sequences.
- Color/Unicode: `xterm` (colortest scripts, `resize`), `locales` (en_US.UTF-8 + ja_JP.UTF-8 for wide chars), Markus Kuhn `UTF-8-demo.txt`.
- Automated conformance: `python3 git` + esctest (github.com/GeorgeNachman/esctest) — requires DECRCRA support in vendored XtermSharp (not yet implemented).
- Throughput: `pv` (rate-limited trickle → split UTF-8), `yes`/`seq`/`base64 /dev/urandom` floods.
- Auth matrix: sshd `KbdInteractiveAuthentication yes` (keyboard-interactive never tested live — server currently offers only publickey,password); ed25519/rsa/ecdsa keys incl. passphrase-protected in `~testbash/.ssh/authorized_keys`; `dropbear` on port 2222 with a different host key → TOFU mismatch path + host-key algorithm variety.
- Optional: `iproute2` tc netem (latency/loss), sshd `ClientAliveInterval` / `TMOUT` for idle-disconnect tests.
- Essentials one-liner: `sudo apt install vim htop tmux mc nano kbd xterm locales pv python3 git curl dropbear`

1. **Authentication & Session Persistence:**
* Connect using an `Ed25519` OpenSSH private key.
* Connect using a passphrase-protected `.ppk` v3 key.
* Connect using interactive password authentication (password prompt rendered inside terminal, not stored in `sessions.json`).
* Save a session profile, restart the application, and verify `Host`, `Port`, `Username`, `KeyPath`, and `FontSize` reload accurately.


2. **TUI Application Compatibility:**
* Launch `htop`: verify 256-color/TrueColor rendering, box-drawing characters (`┌─┐│└─┘`), and live updates without screen tearing or cursor misalignment.
* Launch `vim` or `nano`: verify alternate screen buffer (`\e[?1049h`) activates on open and restores the previous shell scrollback cleanly on exit (`\e[?1049l`).


3. **Throughput & Responsiveness (Flood Test):**
* Execute `yes "LightSshClient throughput test line 0123456789" | head -n 100000` (or `yes` for 5 seconds).
* **Pass Criteria:** UI thread remains responsive (window draggable, menu clickable), frame rate stays capped at ~60 FPS, and pressing `Ctrl+C` (`0x03`) interrupts the remote process within `< 250 ms`.


4. **Dynamic Terminal Resize (`SIGWINCH`):**
* Maximize and restore `MainWindow` while running `htop` or `vim`.
* **Pass Criteria:** Remote shell (`tput cols` / `tput lines`) immediately reflects the new column/row count and redraws without wrapped/corrupted lines.


