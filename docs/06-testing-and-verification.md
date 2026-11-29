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

1. **`PpkKeyAdapterTests`**
* **Test 1 (PPK v2 Unencrypted):** Load an embedded test vector `.ppk` v2 RSA/Ed25519 key with `Encryption: none` -> verify conversion produces a valid `PrivateKeyFile` without throwing.
* **Test 2 (PPK v2 Passphrase-Protected):** Load an AES-256-CBC encrypted `.ppk` v2 key with valid passphrase -> verify successful decryption; verify invalid passphrase throws `CryptographicException` / `SshPassPhraseNullOrEmptyException`.
* **Test 3 (PPK v3 Argon2id):** Load a PuTTYgen `.ppk` v3 key encrypted with Argon2id -> verify successful key derivation and `PrivateKeyFile` instantiation.
* **Test 4 (OpenSSH Passthrough):** Pass a standard `-----BEGIN OPENSSH PRIVATE KEY-----` file path -> verify `PpkKeyAdapter` bypasses `.ppk` parsing and loads directly via `PrivateKeyFile`.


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

Before declaring Milestone 5 complete, verify all functional behaviors against a local or containerized OpenSSH server:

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


