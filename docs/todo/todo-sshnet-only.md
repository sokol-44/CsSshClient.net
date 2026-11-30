# SSH.NET-Only Feature Gap Register (0.1.35)

Source: `docs/project-prompts/0.1.33-add-sshnet-client-feature-parity.md` §4.
Features present in SSH.NET 2026.0.1 but absent from the PuTTY 0.85 /
OpenSSH-portable / Dropbear-dbclient client surfaces used for parity research.
No product tasks are created for them in 0.1.33 — this register records the
trade-off only. Per-feature historical rationale is **inferred** from the
library's documented purpose (DeepWiki does not record why each API was added;
user accepted this on 2026-11-30).

| Feature | Why SSH.NET added it (inferred) | Effort | Recommendation |
| --- | --- | --- | --- |
| `NetConfClient` | NETCONF RFC 6242 device configuration over SSH; library breadth beyond terminal use | ~1–2 d + tests | **NO** — outside the terminal-client scope |
| Async API surface (`ConnectAsync`, SFTP/SCP async) | Non-blocking .NET callers / UI responsiveness | Internal only | **NO UI change** — adopt internally where it removes thread waits |
| Ordered algorithm collections + channel-request registry | Caller-controlled negotiation and extensibility | ~0.5 d | **YES** — consumed by 0.1.33 T1 |
| Strict KEX pseudo-algorithm | Pre-auth downgrade mitigation (OpenSSH-origin); automatic in SSH.NET | 0 (automatic) | **YES** — already active; expose negotiated result only, no option |
| PQC hybrid KEX (`mlkem768x25519`, `sntrup761x25519`) | Quantum-resistant transport | ~0.5 d (algorithm list) | **Conditional** — expose via 0.1.33 preference lists only if present in the target OpenSSH/PuTTY builds; otherwise leave as a gap |
| Serialization, Suite B | Unverified in DeepWiki excerpts | n/a | Do not plan |

## Notes

- PQC algorithm availability in the rig's OpenSSH and PuTTY builds is unverified;
  do not add PQC names to default lists. Users can request them explicitly via
  `-o KexAlgorithms=` once verified.
- PuTTY itself has no DeepWiki index; its feature inventory came from the
  official 0.85 manual (`https://the.earth.li/~sgtatham/putty/latest/htmldoc/`).
- 0.1.35 update: `SftpClient`/`ScpClient` were consumed via reflection-verified
  stream APIs (no new SSH.NET-only items). GOTCHA: `ScpClient(ConnectionInfo)`
  is marked **obsolete** in 2026.0.1 (remote command injection with unescaped
  paths) — the `IRemotePathTransformation` overload with
  `RemotePathTransformation.ShellQuote` is required; `SftpClient` has no such
  restriction. Async SFTP methods exist but were not used: sync callbacks are
  wrapped in `Task.Run` with a finite `OperationTimeout` (same responsiveness,
  one progress contract). Rig round-trips remain manual-only.
- 0.1.34 update: SSH.NET has **no native ProxyJump** (DeepWiki-verified). It is
  composed from per-hop `SshClient` + `ForwardedPortLocal` in
  `ProxyJumpConnector` (`docs/todo/todo-proxyjump.md`); live two-hop rig
  validation is pending, not an SSH.NET-only feature. Forwarding/proxy APIs
  (`ForwardedPort*`, proxy-aware `ConnectionInfo`) ARE native and were consumed
  in 0.1.34 T2/T3 — no new SSH.NET-only items were added.
