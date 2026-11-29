# SSH.NET 2026.0.1 Dependency Verification (0.1.1 T15)

Date: 2026-11-22. Method: reflection inventory of `ConnectionInfo` defaults
(temp probe against the pinned NuGet assembly), upstream release-notes review,
local TCP-fake tests (`PuttyTransportRegressionTests`), rig scenarios
(`big-transfer`, `connect-timeout`).

## Covered-by-dependency (no client code exists or is needed)

| PuTTY changelog class | SSH.NET mitigation | Evidence |
|---|---|---|
| Terrapin (CVE-2023-48795) prefix truncation | OpenSSH strict-kex extension, PR #1366, shipped **2024.1.0** | release notes; `kex-strict-s-v00@openssh.com` literal present in assembly; client pseudo-algo appended dynamically at KEXINIT |
| Terrapin via cipher choice | `chacha20-poly1305@openssh.com` + `aes128/256-gcm@openssh.com` AEAD defaults | `ConnectionInfo.Encryptions` inventory (test-pinned) |
| rsa-sha2 signature padding (0.83 class) | `rsa-sha2-512/256` host-key defaults; 2026.0.1 PR #1855 pads RSA signatures with leading zeroes removed | inventory + release notes |
| Hostile pre-auth flood / tight loop (0.76/0.85) | 2026.0.0 GHSA-h5q6-2gr6-3g3m caps version-exchange data; GHSA-vhpg-4g9v-rppq fixes `Channel.SendData` infinite loop on RemotePacketSize=0; 2026.0.1 GHSA-fpgr-j7rx-jw2p validates collection sizes | `Putty076_PreAuthGarbageFlood_FailsFastBounded` (8 MB garbage → fail ≤10 s) |
| Connect timeout at login prompt (0.83) | `ConnectionInfo.Timeout = 10 s` set by `SshNetSession.BuildConnectionInfo`; 2024.2.0 #1502 fixed ConnectAsync ignoring it | rig `connect-timeout`: `SshOperationTimeoutException` at ~10.02 s |
| Server closes immediately after ident (0.79) | SSH.NET surfaces the close as an exception; `SshNetSession` teardown order (cancel read loop → dispose stream → await loop → dispose client) avoids ObjectDisposedException races | `Putty079_ServerClosesAfterIdent_FailsFastCleanDispose` |
| >window-size transfer stall | SSH.NET channel window-adjust handling; 2026.0.1 #1821 OS auto-tuned socket buffers | rig `big-transfer`: 4 MB down + 256 KB up, md5 verified both directions |

## Algorithm inventory (defaults, ordered by preference)

- **KEX**: mlkem768x25519-sha256, sntrup761x25519-sha512 (+@openssh.com),
  curve25519-sha256 (+@libssh.org), ecdh-sha2-nistp256/384/521,
  dh-group-exchange-sha256, group16/18-sha512, group14-sha256,
  legacy sha1 variants last.
- **Host key**: ed25519/ecdsa/rsa-sha2 certs first, then ssh-ed25519,
  ecdsa-nistp*, rsa-sha2-512/256, ssh-rsa (SHA-1) last-resort.
- **Encryption**: aes128/192/256-ctr, aes128/256-gcm@openssh.com,
  chacha20-poly1305@openssh.com, then CBC fallbacks.
- **MAC**: hmac-sha2-256/512, hmac-sha1, ETM variants
  (hmac-sha2-256/512-etm, hmac-sha1-etm).

## Known gaps / notes

- Legacy algorithms (sha1 kex, ssh-rsa, CBC, 3des) remain enabled as
  fallbacks. Weak-algorithm policy hardening is tracked in T16 (document
  defaults; no silent policy change in a PATCH).
- Rig runs OpenSSH 10.0p2; port 2222 is dropbear 2025.89 (do not use for
  test listeners). `connect-timeout` uses port 2299 with exact-pattern pkill
  cleanup (verified: no leftover listener).
- SSH.NET strings are UTF-16 in the assembly; ASCII byte scans give false
  negatives (use `Encoding.Unicode` or reflection).
