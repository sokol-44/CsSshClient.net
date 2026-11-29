# 02 — SSH.NET Integration & Authentication Specification

> **Status update (Milestone 2 complete):** SSH.NET `2026.0.1` parses PuTTY `.ppk` v2/v3 **natively**
> (including Argon2 KDF), so the custom `PpkKeyAdapter` described in §4 was NOT shipped;
> the prototype and all environment findings are stashed under `stash/ppk-adapter/` (reference only).
> `SshNetSession` loads keys via `new PrivateKeyFile(path, passphrase)` with a bounded
> passphrase-prompt retry loop. Password auth uses `PromptPasswordAuthenticationMethod`
> (lazy prompt, only when the server selects "password") alongside keyboard-interactive
> (`AuthenticationPromptBridge`). Live-verified against a password-only test server.

## 1. Module Overview & Constraints
- **Project:** `src/LightSshClient.Ssh/LightSshClient.Ssh.csproj`
- **Target Framework:** `net10.0` (`<Nullable>enable</Nullable>`)
- **Allowed Dependencies:** `LightSshClient.Core`, `SSH.NET` (`>= 2024.2.0`), `Konscious.Security.Cryptography.Argon2` (only if implementing `.ppk` v3 passphrase derivation).
- **Strict Boundary:** Zero references to `Avalonia`, `SkiaSharp`, or `XtermSharp`. Communicate strictly via `ISshSession`, `SessionProfile`, and `HostFingerprint` defined in `LightSshClient.Core`.

---

## 2. `SshNetSession` Implementation (`ISshSession`)

### 2.1 Connection & Authentication Setup
1. **Authentication Methods (`ConnectionInfo`):**
   - If `SessionProfile.KeyPath` is non-empty:
     - Load the private key via `PpkKeyAdapter.LoadPrivateKey(profile.KeyPath, passphrase)` (handles both OpenSSH PEM/RFC4716 and PuTTY `.ppk` v2/v3).
     - Register `PrivateKeyAuthenticationMethod(profile.Username, keyFile)`.
   - Always register `KeyboardInteractiveAuthenticationMethod(profile.Username)` as a fallback/secondary method so interactive password or 2FA prompts work seamlessly inside the terminal stream.
   - If `KeyPath` is empty, rely on `KeyboardInteractiveAuthenticationMethod` and/or `PasswordAuthenticationMethod` (prompted via UI callback, never persisted to disk).
2. **Client Configuration:**
   - Set `SshClient.KeepAliveInterval = TimeSpan.FromSeconds(15)` to prevent NAT/firewall idle drops.
   - Set `ConnectionInfo.Timeout = TimeSpan.FromSeconds(10)`.
   - Subscribe to `SshClient.HostKeyReceived` **before** calling `ConnectAsync()` and delegate verification to `KnownHostsVerifier`.
3. **Shell Stream Initialization:**
   - Create `ShellStream` via:
     ```csharp
     _shellStream = _client.CreateShellStream(
         terminalName: "xterm-256color",
         columns: initialCols,
         rows: initialRows,
         width: initialWidthPx,
         height: initialHeightPx,
         bufferSize: 65536);
     ```

### 2.2 Background Read Loop & Memory Discipline
- Start a dedicated background loop (`Task.Run(() => ReadLoopAsync(_cts.Token))`) immediately after `CreateShellStream`.
- Rent a reusable buffer from `ArrayPool<byte>.Shared.Rent(16384)` (16 KB) for the lifetime of the session; return it in `DisposeAsync()`.
- Read asynchronously using `await _shellStream.ReadAsync(buffer.AsMemory(), ct)`.
- When `bytesRead > 0`, invoke `DataReceived?.Invoke(buffer.AsMemory(0, bytesRead))`.
  - **CRITICAL:** Subscribers (`ITerminalBridge`) must consume or copy the `ReadOnlyMemory<byte>` synchronously inside the event callback, because `buffer` is overwritten on the next loop iteration.
- When `bytesRead == 0` or an `SshException` / `SocketException` occurs:
  - Transition state to disconnected and invoke `Disconnected?.Invoke(reason)` once (guarded via `Interlocked.Exchange`).

### 2.3 Writing & Terminal Resizing
- **`SendAsync(ReadOnlyMemory<byte> data, CancellationToken ct)`:**
  - Guard writes with a `SemaphoreSlim(1, 1)` (`_writeLock`) because `ShellStream.WriteAsync` is not thread-safe across concurrent UI key events and terminal auto-responses (e.g., `DA` Device Attributes queries).
  - Call `await _shellStream.WriteAsync(data, ct)` followed by `await _shellStream.FlushAsync(ct)`.
- **`ResizeTerminal(uint columns, uint rows, uint widthPx, uint heightPx)`:**
  - Validate `columns > 0 && rows > 0`.
  - Send the SSH `window-change` channel request via `_shellStream.SendWindowChangeRequest(columns, rows, widthPx, heightPx)` (or reflection/internal channel call if using an older wrapper; in `SSH.NET >= 2024.2.0`, use `IShellStream.SendWindowChangeRequest`).

---

## 3. Host Key Verification (`KnownHostsVerifier`)

Implement Trust-On-First-Use (TOFU) host key verification:
1. Compute SHA-256 fingerprint of `HostKeyEventArgs.HostKey`:
   `$"SHA256:{Convert.ToBase64String(SHA256.HashData(e.HostKey)).TrimEnd('=')}"`
2. Query `ISessionStorage.GetHostFingerprintAsync(host, port)`:
   - **Match found & fingerprint equals stored value:** Set `e.CanTrust = true`.
   - **Match found & fingerprint DIFFERS (MITM warning):** Set `e.CanTrust = false` and surface a high-severity warning callback (`Func<HostFingerprint, HostKeyMismatchAction, Task<bool>>`) requiring explicit user confirmation before overwriting.
   - **No match found (First connection):** Invoke user confirmation callback (`Func<HostFingerprint, Task<bool>>`). If accepted, persist via `ISessionStorage.SaveHostFingerprintAsync(...)` and set `e.CanTrust = true`; otherwise set `e.CanTrust = false`.

---

## 4. PuTTY `.ppk` Key Adapter (`PpkKeyAdapter`)

`SSH.NET` natively parses OpenSSH (`-----BEGIN OPENSSH PRIVATE KEY-----`) and PEM (`-----BEGIN RSA/EC PRIVATE KEY-----`) keys, but **does not** natively parse PuTTY `.ppk` files. `PpkKeyAdapter` converts `.ppk` files in memory into OpenSSH PEM/binary format wrapped in a `MemoryStream` and passes it to `new PrivateKeyFile(memoryStream, passphrase)`.

### 4.1 Format Detection
- Read the first line of the file:
  - If it starts with `-----BEGIN `, pass the file stream directly to `new PrivateKeyFile(stream, passphrase)`.
  - If it starts with `PuTTY-User-Key-File-2:` or `PuTTY-User-Key-File-3:`, execute the `.ppk` parser below.

### 4.2 `.ppk` Header Parsing Rules
Parse line-by-line (`\r\n` or `\n`):
1. `PuTTY-User-Key-File-<version>: <algorithm>` (`version` must be `2` or `3`; `algorithm` is `ssh-rsa`, `ssh-ed25519`, or `ecdsa-sha2-nistp256/384/521`).
2. `Encryption: <cipher>` (`none` or `aes256-cbc`).
3. `Comment: <comment_string>`
4. `Public-Lines: <N>` followed by `N` base64 lines → decode to `byte[] publicBlob`.
5. **If `version == 3` and `Encryption != "none"`:**
   - Parse `Key-Derivation: <kdf>` (`Argon2id`, `Argon2i`, or `Argon2d`).
   - Parse `Argon2-Memory: <uint_kb>`, `Argon2-Passes: <uint>`, `Argon2-Parallelism: <uint>`, `Argon2-Salt: <hex_string>`.
6. `Private-Lines: <M>` followed by `M` base64 lines → decode to `byte[] privateBlob`.
7. `Private-MAC: <hex_mac>` (64-char hex HMAC-SHA256).

### 4.3 Key Derivation & Decryption
- **When `Encryption == "none"`:**
  - `cipherKey = Array.Empty<byte>()`, `iv = Array.Empty<byte>()`, `macKey = SHA256.HashData(Encoding.ASCII.GetBytes("putty-private-key-file-mac-key"))` (for v2; for v3 `macKey` is empty 0-byte key when unencrypted).
- **When `Encryption == "aes256-cbc"`:**
  - Require non-null `passphrase` (throw `SshPassPhraseNullOrEmptyException` if null/empty so UI can prompt).
  - **PPK v2 KDF:**
    - `k1 = SHA1(0x00000000 || passphrase)` (20 bytes)
    - `k2 = SHA1(0x00000001 || passphrase)` (20 bytes)
    - `cipherKey = (k1 || k2)[0..32]` (32 bytes), `iv = new byte[16]` (all zeros), `macKey = SHA1("putty-private-key-file-mac-key" || passphrase)`.
  - **PPK v3 KDF:**
    - Derive 80 bytes using Argon2 (`Argon2id` / `Argon2i` / `Argon2d`) with `salt = Convert.FromHexString(argon2Salt)`, `MemorySize = argon2Memory`, `Iterations = argon2Passes`, `DegreeOfParallelism = argon2Parallelism`.
    - Split 80 bytes into: `cipherKey = derived[0..32]`, `iv = derived[32..48]`, `macKey = derived[48..80]`.
  - Decrypt `privateBlob` using `Aes.Create()` (`CipherMode.CBC`, `PaddingMode.None`, `Key = cipherKey`, `IV = iv`).

### 4.4 MAC Verification & OpenSSH Serialization
1. Verify `Private-MAC` using `HMACSHA256.HashData(macKey, macPayload)` where `macPayload` encodes SSH-2 length-prefixed (`uint32` big-endian) strings:
   `algorithm`, `encryption`, `comment`, `publicBlob`, `decryptedPrivateBlob` (plus KDF parameters for v3).
   - Use `CryptographicOperations.FixedTimeEquals`. Throw `CryptographicException("Invalid PPK passphrase or corrupted key file.")` on mismatch.
2. Serialize `(publicBlob, decryptedPrivateBlob)` into an unencrypted `openssh-key-v1` binary blob (magic `"openssh-key-v1\0"`, cipher `"none"`, kdf `"none"`, public key, private key + random checkint + padding `1, 2, 3...`), Base64-wrap at 70 chars with `-----BEGIN OPENSSH PRIVATE KEY-----` / `-----END OPENSSH PRIVATE KEY-----`, and return `new PrivateKeyFile(new MemoryStream(pemBytes))`.
3. **Security Hygiene:** Zero out `cipherKey`, `iv`, `macKey`, and `decryptedPrivateBlob` via `CryptographicOperations.ZeroMemory(...)` in a `finally` block.