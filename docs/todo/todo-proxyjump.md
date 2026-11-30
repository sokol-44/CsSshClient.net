# ProxyJump Gap Register (0.1.34)

`docs/project-prompts/0.1.34-add-forwarding-and-proxy.md` T4. SSH.NET 2026.0.1
has **no native ProxyJump** (DeepWiki-verified); 0.1.34 composes one from real
per-hop `SshClient`s + `ForwardedPortLocal` listeners (`ProxyJumpConnector`).

## Shipped composition

- Hops parsed from `-o ProxyJump=` via `ProxyJumpParser` (max 3, loop/host-repeat
  rejected, IPv6 bracket literals rejected explicitly).
- Each hop is a full SSH connection with its **own** TOFU host-key decision and
  auth. Destination-only config (destination proxy, forwards, ProxyJump, OSC/UI
  flags) is deliberately NOT applied to hops (OpenSSH parity).
- Hop i's loopback forward carries hop i+1 (or the final target for the last
  hop); the destination client connects to the last forward.
- Teardown is reverse order: destination client → jump forwards → jump clients.

## Pending validation / limitations

| Item | Status | Alternative / next action |
| --- | --- | --- |
| Live two-hop auth + TOFU round-trip on the LAN rig | **PENDING** — `dev.ps1 rig` is manual-only (never an automated gate); offline chain tests cover order/profile isolation/teardown | Run the `proxyjump-two-hop` RigProbe scenario (authored in 0.1.34 T5) with `GatewayPorts`/`AllowTcpForwarding` enabled on rig sshd |
| Server-side `AllowTcpForwarding` disabled on a jump host | Forward `Start()` throws; chain rolls back and connect fails with a diagnostic | Enable on server or use a different jump host |
| IPv6 literal hop addresses | Rejected by parser (colon ambiguity) | Use a DNS name / IPv4; dedicated bracket-aware grammar is a separate spec |
| More than 3 hops | Rejected (`ProxyJump supports at most 3 hops`) | Raise `ProxyJumpParser.MaxHops` only with rig evidence |
| `-J` CLI switch | Not implemented (only `-o ProxyJump=`) | Use `-o ProxyJump=`; `-J` stays in `todo-command-line.md` |
| ProxyCommand (process/fd bridge) | Not implemented; SSH.NET exposes only host/port/credential proxies | Dedicated spec if needed; see `docs/todo/todo-sshnet-only.md` |
| Agent forwarding (`-A`) across hops | Not implemented (SSH.NET has no evidenced API) | `docs/todo/todo-agents.md` |

## Security invariants

- Host-key verification is applied to **every hop**, never reused from the
  destination (TOFU decisions stay per-host).
- Proxy password, key passphrases and interactive passwords are never persisted
  or emitted to diagnostics; hop profiles contain only non-secret metadata.
