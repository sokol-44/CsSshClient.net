# Implementation Plan: 0.1.4 — Windows OpenSSH Agent Support

Source spec: `docs/project-prompts/0.1.4-add-agents.md` (user prompt; generated files here).
Governing base specs (linked): [00-architecture](../0.1.0/00-architecture-and-boundaries.md) ·
[01-contracts](../0.1.0/01-core-contracts.md) ·
[02-ssh-ppk](../0.1.0/02-ssh-and-ppk-spec.md) ·
[07-versioning](../0.1.0/07-versioning-and-spec-schema.md).
Task list: `docs/prompt/0.1.4/todo.md`. Gap register: `docs/todo/todo-agents.md`.

## Overview

Agent-based publickey authentication against Windows OpenSSH-compatible
agents (native `ssh-agent` service pipe, KeeAgent, any agent speaking the
OpenSSH agent protocol on `\\.\pipe\openssh-ssh-agent` or `SSH_AUTH_SOCK`).
Agent FORWARDING (`-A`) stays out of scope (architecture: no forwarding);
`-A` keeps failing fast per 0.1.3.

## Recon facts (verified 2026-11-23, this machine + SSH.NET 2026.0.1)

- SSH.NET 2026.0.1 has NO agent support (no Agent/Pageant types).
- `Session.SendMessage`/`WaitOnHandle` are INTERNAL → a custom
  `AuthenticationMethod` would need reflection. **Avoided**: subclass the
  public `PrivateKeyAuthenticationMethod` and feed it an `IPrivateKeySource`
  (public) whose `HostKeyAlgorithms` are custom `HostAlgorithm` subclasses
  (public abstract, protected ctor, abstract `Data`/`Sign`/`VerifySignature`).
  The base class does all session messaging; our `Sign(byte[])` delegates to
  the agent. Zero reflection.
- Signature wire format: `Sign` must return `string(algorithm)+string(sig)` —
  exactly the agent's `SSH2_AGENT_SIGN_RESPONSE` blob → pass-through.
- RSA blobs use format id `ssh-rsa` while the request algorithm is
  `rsa-sha2-512/256` (mirrors `KeyHostAlgorithm.KeyData` behavior). Agent sign
  flags: `SSH_AGENT_RSA_SHA2_256=0x02`, `SSH_AGENT_RSA_SHA2_512=0x04`.
- This machine: `ssh-agent` service Stopped/Disabled, BUT
  `\\.\pipe\openssh-ssh-agent` is live (KeePass/KeeAgent) with 3 keys;
  `ssh-add -l` works via `C:\Windows\System32\OpenSSH\ssh-add.exe` (not on
  PATH). `SSH_AUTH_SOCK` unset. Spec §1 environment isolation is real here:
  the pipe owner is KeeAgent, not the Windows service.
- `NamedPipeClientStream.Connect(timeout)` internally retries
  `ERROR_PIPE_BUSY` (WaitNamedPipe loop) — spec §2 busy handling for free.

## Architecture

All agent code in `src/LightSshClient.Ssh/Agent/` (Ssh layer; Core stays
BCL-only, no SSH.NET types leak to Terminal/Desktop):

- `AgentEndpoint.Resolve(string? sshAuthSock, bool isWindows)` — pure
  resolver: `SSH_AUTH_SOCK` wins (`\\.\pipe\…`/`//./pipe/…` → named pipe,
  otherwise AF_UNIX path); unset+Windows → `\\.\pipe\openssh-ssh-agent`;
  unset+Unix → error. Cygwin/MSYS socket files are NOT AF_UNIX sockets →
  actionable error (gap register).
- `AgentConnection` — framing (uint32 BE length + payload, max 256 KB like
  OpenSSH `AGENT_MAX_LEN`), serialized request/response under a semaphore,
  connect timeout 2 s, I/O timeout 5 s, partial-read-safe (`ReadExactly`).
  Transport: `NamedPipeClientStream` or AF_UNIX `Socket` → `Stream` seam for
  mock tests.
- `SshAgentClient` — protocol: `REQUEST_IDENTITIES(11)`→`IDENTITIES_ANSWER(12)`
  (blob+comment pairs, cap 1024), `SIGN_REQUEST(13)`→`SIGN_RESPONSE(14)`,
  `FAILURE(5)` → clean exception. Supported key types: ssh-ed25519,
  ecdsa-sha2-nistp256/384/521, ssh-rsa→(rsa-sha2-512, rsa-sha2-256), cert
  variants (`*-cert-v01@openssh.com`) pass-through. ssh-dss / sk-* skipped
  with a debug line (gap register).
- `AgentPrivateKeySource : IPrivateKeySource, IDisposable` +
  `AgentHostAlgorithm : HostAlgorithm` (Name=signature algorithm,
  Data=agent blob, Sign=agent round-trip with flags, VerifySignature=false —
  never used for client auth).
- `SessionProfile.IdentityAgent` (string?, persisted non-secret):
  null → default (agent enabled, SSH_AUTH_SOCK→default pipe); `"none"` →
  disabled; other → explicit endpoint override. Mirrors OpenSSH
  `IdentityAgent`. CLI: `-o IdentityAgent=none|SSH_AUTH_SOCK|<pipe path>`
  (whitelist extension; `SSH_AUTH_SOCK` literal = default resolution).
- `SshNetSession.BuildConnectionInfo` order: **agent → -i keyfile →
  keyboard-interactive → password**. Agent unreachable/stopped/empty →
  debug1 line with actionable hint (`Get-Service ssh-agent`) + graceful
  fall-through (spec §4). Agent connection is per-SSH-connection; disposed
  with the session.
- Diagnostics (0.1.2 seam): level 1 endpoint + identity count + auth
  selection; level 2 per-key fingerprint (SHA256 of blob — public data) +
  sign requests (algorithm + byte count only). Secrets never logged: agent
  protocol carries no secrets by design; comments may contain user text →
  logged bounded (256 chars).

## Recommended actions (user directive)

- Default agent ON (OpenSSH parity; no agent → instant skip, no behavior
  change for password users).
- Old agent returns `ssh-rsa` signature for a `rsa-sha2-*` request → log
  mismatch, pass through (server rejects → next algorithm/key → fallback).
  No silent SHA-1 downgrade of the request itself.
- Third-party agents (spec §4 "optional scope"): supported implicitly —
  anything speaking the protocol on the pipe works (KeeAgent verified live).
  Pageant `WM_COPYDATA` NOT implemented (different protocol; gap register).
- Agent forwarding, `ssh-add` UI, key generation: out of scope (gap register).
- Rig integration (spec §5): deterministic scenarios via an in-proc agent
  server (real SSH.NET key crypto, mock endpoint) on a custom pipe +
  `SSH_AUTH_SOCK` override; PLUS a live system-agent scenario using
  `ssh-add`/`ssh-add -d` of the rig key against the running pipe owner.

## Testing notes

Spec §5 unit/mock: in-proc `NamedPipeServerStream` tests — busy retry,
FILE_NOT_FOUND (service stopped), malformed length prefixes (0, >max),
partial reads/writes, FAILURE responses, truncated identity answers.
Integration: rig `agent-auth` (system agent via ssh-add), `agent-custom-pipe`
(SSH_AUTH_SOCK override + real sshd auth), `agent-fallback` (dead endpoint →
password auth still succeeds). Full rig suite re-run as regression.

## Task list

1. T1 Endpoint resolver + framing/transport + protocol client + mock-pipe tests.
2. T2 AgentPrivateKeySource/HostAlgorithm + SessionProfile.IdentityAgent +
   SshNetSession wiring + tests.
3. T3 CLI `-o IdentityAgent` + Desktop flow-through + tests; checkpoint A.
4. T4 Rig scenarios ×3 + `docs/todo/todo-agents.md`; checkpoint B.
5. T5 Release wrap-up: version 0.1.4, docs/usage/README/AGENTS, memories,
   Release gates, commit, tag v0.1.4.

## Risks

| Risk | Mitigation |
| --- | --- |
| Agent blocks auth thread | 2 s connect / 5 s I/O timeouts; failure → fall-through |
| Old agent SHA-1 signatures | flags per algorithm; mismatch logged; server-side rejection → next key |
| Modifying user's live agent (rig) | ssh-add then ssh-add -d in finally; scenario asserts removal |
| Cygwin SSH_AUTH_SOCK misdetected as AF_UNIX | resolver rejects non-pipe Windows paths with actionable error |
| KeeAgent confirmation prompts | rig uses its own added key (no constraint); documented |

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.