# STASH — PuTTY `.ppk` Key Adapter (SUPERSEDED — kept for reference only)

**Update (2026-11-22): SSH.NET 2026.0.1 parses PuTTY `.ppk` v2 AND v3 natively**
(`PrivateKeyFile` has a built-in `PuTTY` parser incl. Argon2id/i/d via BouncyCastle
and the v2 SHA-1 KDF — verified by decompiling `Renci.SshNet.dll`). The custom
adapter below is therefore **obsolete**; `SshNetSession` loads `.ppk` files
directly through `new PrivateKeyFile(path, passphrase)`. A real WinSCP-generated
`.ppk` v3 vector loads successfully (test `PpkV3UnencryptedVector_LoadsNatively`).
Do NOT restore this code unless SSH.NET's native parser proves insufficient.

Originally deferred on user request: Milestone 2 ships with keyboard-interactive
+ lazy password auth (verified live against 192.168.0.12). Everything gathered is
preserved here. **Nothing in `stash/` is compiled** (outside `src/`/`tests/`).

## Contents

| File | What it is | State |
| --- | --- | --- |
| `PpkKeyAdapter.cs` | Full `.ppk` v2/v3 parser: line format, v2 SHA-1 KDF, v3 Argon2id/i/d KDF, AES-256-CBC decrypt (no padding), HMAC-SHA-256 `Private-MAC` verify (constant-time), memory scrubbing | Compiles; **MAC/decrypt path never validated against a real PuTTYgen vector** |
| `OpenSshKeySerializer.cs` | Converts decrypted PPK blobs to unencrypted `openssh-key-v1` PEM for `Renci.SshNet.PrivateKeyFile` (ssh-rsa / ssh-ed25519 / ecdsa-nistp256/384/521 field remapping) | Compiles; untested end-to-end |
| `SshDataPrimitives.cs` | SSH-2 wire reader/writer (`uint32` length-prefixed strings) used by the two above | Compiles |

## How to restore

1. Move the three `.cs` files back to `src/LightSshClient.Ssh/`.
2. Re-add the package (only dependency the adapter needs beyond SSH.NET):
   ```powershell
   dotnet add src/LightSshClient.Ssh/LightSshClient.Ssh.csproj package Konscious.Security.Cryptography.Argon2 --version 1.3.1
   ```
3. In `SshNetSession.LoadKeyWithPassphrasePrompt`, replace the direct
   `new PrivateKeyFile(keyPath, passphrase)` call with
   `PpkKeyAdapter.LoadPrivateKey(keyPath, passphrase)` (the adapter itself
   passes `-----BEGIN ...` PEM/OpenSSH files straight through to SSH.NET).
4. Add the `PpkKeyAdapterTests` from `docs/prompt/0.1.0/06-testing-and-verification.md` §2.A.1
   once real test vectors exist (see blocker below).

## Environment findings (cost us hours — do not re-learn these)

### puttygen.exe 0.85 at `C:\Program Files\Internet\PuTTY` is unusable from this shell
- Every CLI invocation exits **1 with zero stdout/stderr**, including `--version`,
  `-t ed25519 -P -o file`, and OpenSSH→PPK conversion. Tried: direct pwsh call,
  `Start-Process -NoNewWindow`, hidden-window `cmd /c` with file redirection,
  copying the exe to temp, Cygwin bash with `/dev/null` stdin. All exit 1.
- `plink.exe -V` from the *same install* works fine → the install itself is OK.
- `puttygen --help` **hangs** (opens GUI help) — never use as a CLI check.
- Suspected: GUI-subsystem console attach failure in this agent shell session,
  or the exe build ("without embedded help") misbehaving headless. Not diagnosed.
- Valid 0.85 CLI syntax per puttydoc.txt: `-t rsa|dsa|ecdsa|eddsa|ed25519|ed448|rsa1`,
  `-b bits`, `--ppk-param version=3|2,kdf=argon2id|argon2i|argon2d,memory=KB,time=ms|passes=N,parallelism=N`,
  `-E sha256|md5`. Conversion: `puttygen input -O private -o out.ppk --old-passphrase f --new-passphrase f`.

### WinSCP 6.x at `C:\Program Files (x86)\Internet\WinSCP` — works, partially
- `WinSCP.com /keygen <openssh-key> /output=<out.ppk> /comment=... /ini=nul`
  **works** for unencrypted OpenSSH keys → produces **PPK v3, `Encryption: none`**.
  Verified vector: `ed-plain.ppk` (ed25519) generated successfully.
- Encrypted conversion attempts failed:
  - `/passphrase=<file> /passwordsfromfiles` (+ `--new-passphrase=<file>`) → `decryption check failed`
    with both `test-pass-123\n` and `test-pass-123` (no EOL) files. Root cause unknown
    (possibly the input OpenSSH key uses a cipher WinSCP rejects, or passphrase-file semantics differ).
  - puttygen-style `--old-passphrase` alias → `Zbyt wiele parametrów` (too many parameters).
- Not yet tried: literal `/passphrase="test-pass-123"` (not from file);
  `/keygen existing.ppk /changepassphrase` on the working v3 vector;
  `/rawsettings` to force PPK v2; full cygwin `C:\cygwin64` toolchain (`ssh-keygen` exists there).
- Doc: https://winscp.net/eng/docs/commandline — `/keygen` accepts `-o`, `-P`, `-C`,
  `--old-passphrase`, `--new-passphrase` as aliases; `/passwordsfromfiles` makes
  password values file paths (UTF-8/UTF-16, first line only).

### Other
- Windows `ssh-keygen` exists at `C:\Windows\System32\OpenSSH\ssh-keygen.exe`
  (not on PATH). Cygwin also has `/usr/bin/ssh-keygen`. Both generate OpenSSH keys fine.
- OpenSSH test keys already generated (temp dir `...\Temp\opencode\ppk-vectors\`):
  `id_ed25519`, `id_rsa` (2048), `id_ecdsa` (256) — all passphrase `test-pass-123`;
  `id_plain2` unencrypted. Temp files may be cleaned by OS; regenerate if missing.

## Unverified correctness notes for the stashed code
- PPK v2 unencrypted MAC key: code uses `SHA1("putty-private-key-file-mac-key")`
  for both v2 and v3 (label + empty passphrase). v3 unencrypted MAC key should be
  verified against a real WinSCP-produced v3 vector (`ed-plain.ppk` exists!).
- v3 MAC algorithm: PuTTY uses HMAC-SHA-256 for v3 and HMAC-**SHA-1** for v2 —
  the stashed `VerifyMac` uses HMACSHA256 for **both**; v2 is therefore likely WRONG
  and must be fixed when resuming (spec `docs/prompt/0.1.0/02` §4 also says HMAC-SHA1 for v2).
- Argon2 output split 32/16/32 (cipher/IV/MAC) matches the PuTTY spec.
- OpenSSH container padding must be raw `1,2,3...` bytes (already fixed in stash).

## Why deferred
Keyboard-interactive auth already covers the primary UX (password prompts inside
the terminal flow via `ISshSession.PromptSecretCallback`), needs no new packages,
and is unit-testable without external tooling. Windows OpenSSH **agent** integration
(named pipe `\\.\pipe\openssh-ssh-agent`, ssh-agent protocol) was the alternative;
also deferred — keyboard input was fastest.