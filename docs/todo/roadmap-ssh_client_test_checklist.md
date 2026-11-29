# SSH Client Implementation: Test Generation Checklist

Use this checklist to design unit, integration, and fault-injection tests for an SSH client implementation.

---

## 1. Host Key Verification & MITM Protection
- [ ] **Unknown host key:** Verify the client rejects or prompts on an unrecognized host key instead of blindly trusting it.
- [ ] **Known host key match:** Verify connection succeeds when the presented host key matches the `known_hosts` entry.
- [ ] **Host key changed / rotated:** Verify the client fails loudly (and does not silently overwrite) when an existing host presents a different key.
- [ ] **Non-standard port lookup:** Verify `known_hosts` lookup properly keys on `[host]:port` for non-22 ports.
- [ ] **IP / DNS / ProxyJump resolution:** Verify host key verification works consistently across IP addresses, DNS aliases, and `ProxyJump` / bastion targets.
- [ ] **Weak algorithm rejection:** Verify deprecated host key algorithms (e.g., `ssh-rsa` with SHA-1) are rejected by default, while `ssh-ed25519` and `rsa-sha2-256`/`512` are accepted.

## 2. Authentication Edge Cases
- [ ] **Passphrase-protected keys:** Test loading PEM and OpenSSH-format encrypted private keys with correct, incorrect, and empty passphrases, ensuring retry limits are respected.
- [ ] **SSH Agent integration:** Verify signing via `SSH_AUTH_SOCK` works when available, and gracefully falls back to key files or interactive auth when the agent is missing or lacks the key.
- [ ] **Multiple keys & `IdentitiesOnly`:** Test against a server with `MaxAuthTries=6` (or lower) when multiple local keys exist; verify identity ordering and `IdentitiesOnly` prevent premature disconnection.
- [ ] **`keyboard-interactive` vs. `password` auth:** Test against a server requiring `keyboard-interactive` (e.g., PAM/2FA) and verify prompt handling, including hiding input when `echo == false`.
- [ ] **Certificates & hardware keys:** Verify support for SSH user certificates and `sk-*` (FIDO2/U2F) keys if targeted.

## 3. Connection Lifecycle, Timeouts & Keepalives
- [ ] **TCP connect timeout:** Simulate a blackholed IP/port and verify `connect()` aborts within the configured timeout.
- [ ] **Handshake & auth timeouts:** Simulate a server that accepts TCP but stalls during banner exchange, KEX, or authentication.
- [ ] **Keepalive probes:** Simulate a silent NAT/firewall drop (idle TCP connection) and verify `keepalive@openssh.com` / `ping@openssh.com` detects the dead peer after missed thresholds.
- [ ] **Graceful disconnect:** Verify `SSH_MSG_DISCONNECT` is sent on clean shutdown and all sockets, file descriptors, and background tasks/goroutines are cleaned up.
- [ ] **Error/cancellation cleanup:** Verify no resource leaks occur when connections fail mid-handshake or are cancelled by the caller.
- [ ] **Reconnection backoff:** If auto-reconnect is implemented, verify exponential backoff with jitter is applied.

## 4. Transport Layer, KEX & Ciphers
- [ ] **Banner exchange quirks:** Test slow banners, pre-auth banners, `\n` vs `\r\n` line endings, and oversized/malicious banners (ensuring size/line caps prevent OOM).
- [ ] **Algorithm negotiation mismatch:** Test against a server with no overlapping KEX, cipher, MAC, or compression algorithms and verify a clear diagnostic error is returned.
- [ ] **Mid-session rekeying (`SSH_MSG_KEXINIT`):** Trigger data-volume or time-based rekeying during active I/O and verify no frames are lost or reordered.
- [ ] **Packet framing & partial reads:** Simulate fragmented TCP reads (1 byte at a time) and coalesced packets (multiple SSH packets in one `recv()`) to verify buffer framing.

## 5. Channels, PTY, Signals & I/O Handling
- [ ] **Window size / flow control:** Transfer large payloads (> initial window size) in both directions to verify `SSH_MSG_CHANNEL_WINDOW_ADJUST` handling without stalling.
- [ ] **Out-of-order `stdout`, `stderr`, and `exit-status`:** Verify the client drains all remaining `stdout`/`stderr` data and `EOF`/`CLOSE` before returning when `exit-status` arrives early.
- [ ] **PTY allocation & `SIGWINCH`:** Verify `pty-req` sends accurate `TERM`, dimensions, and terminal modes, and that terminal resize events propagate dynamically.
- [ ] **Local terminal raw mode restoration:** Verify original `termios` settings are restored on normal exit, error, panic, and `SIGINT`/`SIGTERM`.
- [ ] **Line-ending preservation:** Verify binary data over non-PTY `exec` channels is not corrupted by `\n` <-> `\r\n` translation.

## 6. Port Forwarding, Subsystems & SFTP
- [ ] **Local (`-L`), Remote (`-R`), and Dynamic (`-D`) forwarding:**
  - [ ] Verify a stalled or closed forwarded socket does not tear down the main SSH session.
  - [ ] Verify clean error handling for port-in-use bind failures and target connection-refused errors.
  - [ ] Verify remote forwarding handles server-assigned dynamic ports (`bind_port = 0`).
- [ ] **Subsystems (e.g., `sftp`):** Verify subsystem framing (e.g., SFTP length-prefixed packets) remains cleanly decoupled from SSH channel framing.

## 7. Concurrency, Security & Error Hygiene
- [ ] **Concurrent channel writes:** Stress-test multiple multiplexed channels and keepalives writing simultaneously to ensure packet framing is synchronized and never interleaved.
- [ ] **Memory & DoS limits:** Test oversized packet lengths, huge string fields, excessive open channels, and oversized auth prompts to verify strict bounds enforcement.
- [ ] **Log & error sanitization:** Audit logs and returned errors during failed auth/connections to ensure private keys, passphrases, passwords, and session secrets are never exposed.