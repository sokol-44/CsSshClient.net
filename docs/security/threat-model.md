# Threat model - CsSshClient.net

Status: living document (0.2.17 baseline). Last reviewed: 2026-12-24.
Scope: CsSshClient.net desktop SSH client (`CsSshClient.Core`, `CsSshClient.Ssh`, `CsSshClient.Desktop`).

## Purpose

Identify trust boundaries, assets, threats, existing controls, and residual risks before hardening changes. This document is the durable reference (Q3); version-specific findings live in `docs/project-prompts/0.2.17/`.

## Assets

| Asset | Location / form | Sensitivity |
|---|---|---|
| Passwords / keyboard-interactive answers | In-memory `string` from UI prompt; passed to SSH.NET auth methods | High (secret) |
| Private key passphrases | In-memory `string`; passed to `PrivateKeyFile` | High (secret) |
| Private key material | On disk (user-selected path, e.g. `~/.ssh/id_*`); loaded by SSH.NET | High (secret) |
| SSH agent signing requests/responses | Agent socket/pipe (out of process) | High (auth capability) |
| Host-key trust decisions | `%APPDATA%/CsSshClient/known_hosts.json` (Win) / `~/.config/CsSshClient/known_hosts.json` | Integrity-critical |
| Session profiles (non-secret) | `%APPDATA%/CsSshClient/sessions.json` (export/import) | Medium (metadata; no secrets) |
| Terminal/session content | In-memory buffers; optional logs/dumps/bundles | Medium/High (may contain secrets/PII) |
| Diagnostics artifacts | `debuglog-*.txt`, dump files, `CsSshClient-diag-*.zip` | Medium/High (may contain paths/usernames/hostnames) |
| Config files | `tools-config.json` / `tools-config.local.json` / OS user-state config | Low/Medium (controls behavior/paths) |

## Trust boundaries and data flows

| ID | Boundary / flow | Direction | Untrusted side | Control owner |
|---|---|---|---|---|
| B1 | CLI args / env vars / config JSON (`DiagnosticsConfigLoader`, `CommandLineParser`) | local in -> process | Local user/process input | Core |
| B2 | Session profile JSON / known_hosts JSON (`JsonSessionStorage`) | disk <-> process | Local filesystem content | Core |
| B3 | SSH network (TCP, SSH protocol, host key, banners, auth, channel data) | remote <-> process | Remote server/network | Ssh (SSH.NET) |
| B4 | Terminal escape sequences / OSC / clipboard (remote output -> terminal parser/UI) | remote data -> local UI | Remote server-controlled output | Terminal (XtermSharp) + Desktop bridge |
| B5 | Local file paths (private key picker, export/import, dump/log dirs, transfer paths) | local UI/fs -> process | User-selected paths / derived paths | Desktop/Core/Ssh |
| B6 | Agent transport (Windows OpenSSH named pipe; AF_UNIX socket where used) | process <-> local OS IPC | Local IPC peer / socket path | Ssh/Agent |
| B7 | ProxyJump / forwarding sockets (local/remote/dynamic forwarding, jump hosts) | network/local socket <-> process | Remote hosts / local clients | Ssh |
| B8 | External URI launch (`AboutWindow` LaunchUriAsync) | process -> OS shell handler | Link target / OS handler | Desktop |
| B9 | Diagnostics export (log/dump/bundle files, file pickers) | process -> local filesystem | Output path / bundle consumer | Core/Desktop |
| B10 | Process memory / crash dumps / swap | process -> OS/storage | OS/debuggers/local admins | OS/runtime (residual) |

## STRIDE summary (per boundary)

| Boundary | S | T | R | I | D | E | Existing controls (verified) | Residual / action |
|---|---|---|---|---|---|---|---|---|
| B1 CLI/env/config | Input can impersonate config | Malformed config/path values | - | Config may reveal paths | Oversized/invalid input | Unsafe mode selection | Typed parsing; `StrictHostKeyChecking=no` rejected; bounded config normalization; safe defaults | T2/T4: path canonicalization for derived paths; keep fail-closed parsing |
| B2 profile/known_hosts | Spoofed local file | Tampered known_hosts/profile JSON | - | Local disclosure of metadata | Corrupt JSON | Trust downgrade if tampered | Atomic write (`.tmp` + move); TOFU host-key verification; no secrets in profiles/export | T4: file permissions/canonical paths where applicable; T5: TOFU fail-closed tests |
| B3 SSH network | MITM server | Session/channel tampering | Limited audit | Credential/session leak | Hang/slowloris | Auth bypass | SSH.NET transport; TOFU known_hosts; fail closed without callback; host-key prompt; connect/IO timeouts | Residual: SSH.NET internals/bugs; #1840 plaintext copies; keep 2026.0.1 (CVE-2026-150233 fixed) |
| B4 terminal/OSC | Malicious terminal output | Escape-sequence injection | - | Clipboard/data exfil | Parser/resource abuse | UI action confusion | XtermSharp parser/OSC caps; OSC 52 gated (`AllowOsc52Write=false`, `AllowOsc52Read=true` default), payload/UTF-8 validation; redaction by construction in logs | T5: threat-model review of `AllowOsc52Read=true` default (OSC52 `?` exfil); OSC8/hyperlink handling out of scope unless present |
| B5 local paths | Path confusion | Symlink/overwrite/traversal | - | Local file disclosure | Path bombs | Write outside root | File pickers for user choice; diagnostics dirs created explicitly; Unix owner-only perms (`0600`/`0700`) for dump/log/bundle | T4: canonical containment + no-symlink/reparse-point + min-depth/ownership checks before destructive ops; Windows ACL best-effort residual |
| B6 agent IPC | Local IPC spoofing | Agent response tampering | - | Key-use oracle | Agent hang | Unauthorized signing | Scoped agent client; no key export; timeouts/cancel | Out of scope: agent forwarding/Pageant/FIDO; residual local-admin/IPC risk |
| B7 proxy/forwarding | Hop impersonation | Forwarding abuse | - | Traffic exposure | Port exhaustion | Reach unintended targets | Existing forwarding/proxy code paths; TOFU per host key verification | Out of scope for 0.2.17 except threat-model note (owned by 1205/1201) |
| B8 URI launch | Spoofed link target | Handler abuse | - | Data leak via handler | - | Dangerous scheme handler | `Uri.TryCreate(..., Absolute)` before launch | **Gap (T5):** no scheme allowlist; add `https` (optionally `http`) only + tests |
| B9 diagnostics export | - | Bundle/path tampering | - | Secret/PII disclosure | Large dumps/log growth | - | DebugLog redaction-by-construction; export sanitization/anonymization/path normalization; owner-only perms on Unix; bundle manifest | T2/T3/T5: verify no secrets in logs; keep scrub rules; residual: native dumps/memory not scrubbed |
| B10 memory/dumps | Local attacker w/ dump access | - | - | Secret disclosure | - | - | No intentional secret logging; best-effort buffer zeroization planned | **Residual (documented):** cannot zero immutable strings, GC/JIT copies, SSH.NET internals (#1840), swap/hibernation/crash dumps in pure managed .NET |

## Abuse cases (minimum set)

- Remote server emits OSC 52 read request to exfiltrate local clipboard contents.
- Remote terminal output contains malicious URI/control chars to phish or confuse operator.
- MITM presents changed host key; client must fail closed unless user explicitly accepts.
- Local attacker plants symlink in dump/log/export path to redirect overwrite/delete.
- Secret (password/passphrase/token) reaches debug log or diagnostic bundle.
- User clicks About link that resolves to non-https scheme handler (`file:`, `ms-*`, etc.).
- SSH teardown deadlocks/hangs on close (DoS / stuck process) if dispose ordering regresses.

## Security controls to preserve

- TOFU host-key verification (`KnownHostsVerifier`), fail closed with no callback.
- Reject `StrictHostKeyChecking=no`; accept only `ask`/`accept-new`.
- No secrets in profiles/exports; no passphrase/key material persistence.
- OSC 52 write disabled by default; payload caps/UTF-8 validation in terminal stack.
- DebugLog redaction-by-construction; bundle sanitization.
- Unix diagnostics permissions `0600` files / `0700` dirs.
- SSH.NET 2026.0.1 pinned unless advisory forces a documented decision.
- `SshNetSession.DisposeAsync` ordering: client before shell stream, no pre-Disconnect, timeout.

## Out of scope / handoffs

- SSH agent forwarding, Pageant, FIDO/security-key UX (`20261213-1201`).
- ProxyJump/ProxyCommand robustness (`20261213-1205`).
- SSH.NET upgrade / crypto-policy / KEX-cipher-MAC policy changes (`20261213-1209`).
- CLI/session-config parity (`20261213-1203`).
- Terminal parser/OSC implementation changes in `XtermSharp.Net` (handoff only).

## References

- OWASP ASVS 5.0.0 / OWASP Top 10:2025 (threat categories).
- Microsoft: `CryptographicOperations.ZeroMemory`, `SecureString` guidance (DE0001).
- SSH.NET: https://github.com/sshnet/SSH.NET/issues/1840, https://github.com/sshnet/SSH.NET/issues/1851, GHSA-h4g8-5qcx-7ccw / CVE-2026-150233.
- Avalonia: https://github.com/AvaloniaUI/Avalonia/issues/20230 / PR 21936.
- Project research: `docs/project-prompts/0.2.17/research-question-dotnet10-security-hardening-choices.md` and `-answer.md`.
