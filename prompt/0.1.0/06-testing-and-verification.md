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

> **Status (2026-11-22): VERIFIED via `tools/RigProbe`** — headless driver running the
> production stack (`SshNetSession` + `TerminalBridge` + vendored engine, no Avalonia)
> against the rig. Run: `dotnet run --project tools/RigProbe` (16/16 PASS).
> Item-by-item results are annotated below. Known rig gaps (not client bugs):
> keyboard-interactive is not offered by the server (covered by unit tests
> `AuthenticationPromptBridgeTests`); GUI drag/menu responsiveness during floods is
> proxied by the terminal-lock acquisition metric (real renderer holds the same lock;
> measured max wait 5–30 ms < one 16 ms–60 FPS frame budget after sliced-feed fix).

Before declaring Milestone 5 complete, verify all functional behaviors against a local or containerized OpenSSH server.

**Provided test server:** `192.168.0.12:22`, user `testssh`, password `testssh`.
- Auth: server offers `publickey,password` (no keyboard-interactive) — exercises `PromptPasswordAuthenticationMethod`.
- Login shell is **`/usr/bin/vttest`** (changed from `/bin/false` on 2026-11-22): connecting immediately launches the VT100/VT220/VT520/xterm compatibility test suite — use it for Milestone 3/5 terminal-emulation verification (cursor movement, screen features, character sets, double-sized chars, color/BCE, keyboard reports). Docs: https://invisible-island.net/vttest/vttest.html and https://xterm.dev/manpage-vttest/. vttest is interactive and menu-driven; exiting it ends the session.
- Host key (TOFU anchor observed): `ssh-ed25519 SHA256:8venokV7E8CDjMB5u/poD7TcJKgfOtgekJ2fvqcSnhc`.
- Verified live (2026-11-22): connect → Debian 13 login banner → **vttest 2.7 (20241208)** main menu. Initial burst ≈1.2 KB with DEC private-mode resets (`?1l ?3l ?4l ?5l ?6l ?7h ?8l ?40h ?45l`), scroll-region reset, SGR reset, charset select, `ED` clear, absolute cursor positioning — the Milestone 3 renderer must handle these on the first screen.

### Recommended host-side tooling — INSTALLED & VERIFIED 2026-11-22
- **`testbash` / `testbash`** (bash shell) added; `testssh` stays the vttest rig. All tools verified present via live probe: vim, htop, tmux, mc, nano, showkey, pv, python3, git, curl, resize, xterm. Locales: C.utf8, en_US.utf8, pl_PL.utf8 (no CJK locale — wide-char tests use UTF-8-demo.txt instead).
- **Keys** in `~testbash/.ssh/`: `id_ed25519`, `id_rsa`, `id_ecdsa` (+ `~/testbash` ed25519 copy) — all passphrase-protected with **`testbash`**. `authorized_keys` was initially absent; on 2026-11-22 the four `.pub` keys were appended to it (server-side change) and **true publickey auth verified live for all three key types** (passphrase prompt only, zero password fallback).
- Local copies of the private keys: `%TEMP%\rig-keys\` (temp — re-fetch via base64 over a password login if cleaned).
- **Dropbear 2025.89 on :2222** — but its ed25519 host key is IDENTICAL to OpenSSH :22 (`SHA256:8ven…`); it reuses the OpenSSH host keys. The TOFU *mismatch* scenario is therefore NOT covered by this rig yet — needs a dropbear-generated host key (`dropbearkey -t ed25519 -f /etc/dropbear/dropbear_ed25519_host_key` or `-p 2222 -E ...` with its own key).
- Server: OpenSSH_10.0p2 Debian-7+deb13u4, Debian 13, kernel 6.12.111, host `debian2`.
- **Bug found & fixed via this rig**: wrong OpenSSH passphrase throws plain `SshException` ("random check bytes … do not match"), not `CryptographicException` — `SshNetSession` retry filter now classifies it via `IsWrongPassphrase` (also covers .ppk "MAC verification failed"); regression tests added. Wrong-then-right passphrase retry verified live (rsa key, 3 prompts, success).
- Still open: keyboard-interactive live test (server may still offer only publickey,password — check `KbdInteractiveAuthentication yes`), TOFU mismatch (needs distinct dropbear host key), esctest (needs DECRCRA in vendored XtermSharp).

1. **Authentication & Session Persistence:** ✅ VERIFIED (RigProbe: password-auth, key-auth-ed25519, key-auth-ppk-v3, wrong-passphrase-retry, tofu-first-use-persist, tofu-mismatch-reject, profile-restart-roundtrip)
* Connect using an `Ed25519` OpenSSH private key. ✅ passphrase-protected key, true publickey (1 prompt, zero password fallback)
* Connect using a passphrase-protected `.ppk` v3 key. ✅ WinSCP-generated Argon2id v3 (`WinSCP.com /keygen <key> /output=<ppk> /passphrase=<pass> /ini=nul` — literal `/passphrase=` works)
* Connect using interactive password authentication (password prompt rendered inside terminal, not stored in `sessions.json`). ✅ prompt routed via dialog port; roundtrip test asserts JSON contains no password/passphrase fields
* Save a session profile, restart the application, and verify `Host`, `Port`, `Username`, `KeyPath`, and `FontSize` reload accurately. ✅ fresh JsonSessionStorage instance over same directory; all fields + ScrollbackLines intact
* Bonus verified: TOFU first-use persist + silent re-connect (fingerprint matches rig anchor `SHA256:8ven…`); TOFU mismatch flagged `IsKeyMismatch` with previous fingerprint and Reject fails closed (bogus pre-seeded anchor — no server key change needed); wrong→right passphrase retry (2 prompts).


2. **TUI Application Compatibility:** ✅ VERIFIED (RigProbe: htop-render, alt-screen-vim, tmux-resize, vttest-first-screen, wide-chars)
* Launch `htop`: verify 256-color/TrueColor rendering, box-drawing characters (`┌─┐│└─┘`), and live updates without screen tearing or cursor misalignment. ✅ (rig htop uses text meters, not box drawing; box glyphs verified separately in wide-chars/unit tests). **Bug found & fixed**: vendored REP (`CSI Ps b`) never advanced the cursor → htop columns garbled; vendor edit makes REP advance/wrap like Print (`RepeatCharacterTests`, 6 tests). Also fixed wcwidth NBSP width (0xA0 must be 1) and `bisearch` off-by-one.
* Launch `vim` or `nano`: verify alternate screen buffer (`\e[?1049h`) activates on open and restores the previous shell scrollback cleanly on exit (`\e[?1049l`). ✅ vim + htop alt-screen enter/exit asserted; shell alive after exit.


3. **Throughput & Responsiveness (Flood Test):** ✅ VERIFIED (RigProbe: flood-ctrl-c)
* Execute `yes "LightSshClient throughput test line 0123456789" | head -n 100000` (or `yes` for 5 seconds). ✅ 100k lines fed THROUGH the parser (no /dev/null).
* **Pass Criteria:** UI thread remains responsive (window draggable, menu clickable), frame rate stays capped at ~60 FPS, and pressing `Ctrl+C` (`0x03`) interrupts the remote process within `< 250 ms`. ✅ Ctrl+C output cessation 0–37 ms across runs; shell alive after SIGINT. UI responsiveness proxied by terminal-lock wait (renderer's contention point): initially 80–130 ms → **fixed via sliced feed** (`TerminalBridge` feeds ≤512-byte slices, releases lock between, ~4 ms parse budget/frame then yields): max wait now 5–30 ms. Slice boundaries mid-escape/mid-UTF-8 covered by `Feed_LargePacket_SlicedMidSequence` + `Feed_SplitUtf8AcrossPackets` tests.


4. **Dynamic Terminal Resize (`SIGWINCH`):** ✅ VERIFIED (RigProbe: sigwinch-resize, tmux-resize)
* Maximize and restore `MainWindow` while running `htop` or `vim`. ✅ headless equivalent: `NotifyViewportResized` 80x24→100x30 (bash) and →120x40 inside tmux.
* **Pass Criteria:** Remote shell (`tput cols` / `tput lines`) immediately reflects the new column/row count and redraws without wrapped/corrupted lines. ✅ bash `SIZE_100x30`; tmux pane `TSIZE_120x39` (tmux reserves 1 row for its status line — expected). GUI resize path shares the same `NotifyViewportResized` call (TerminalControl bounds → grid).


