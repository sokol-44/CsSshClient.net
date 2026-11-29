# SSH Agent Gap Register (0.1.4)

Spec: `docs/project-prompts/0.1.4-add-agents.md`. Implemented: Windows OpenSSH-compatible
agent authentication — endpoint resolution (`SSH_AUTH_SOCK` → default pipe
`\\.\pipe\openssh-ssh-agent`), framed protocol client, identity listing,
signing with RSA SHA-2 flags, graceful fallback, `-o IdentityAgent=` CLI.
Code: `src/LightSshClient.Ssh/Agent/`. Task log: `docs/project-prompts/0.1.4/todo.md`.

## Not implemented (spec items + scope decisions)

| Item | Reason / deferred to |
| --- | --- |
| Agent forwarding (`-A`, `ForwardAgent`, `auth-agent-req@openssh.com` relay, spec §3) | Architecture scope: no forwarding of any kind. `-A` fails fast (0.1.3 parser). |
| Pageant via `WM_COPYDATA` (spec §4 alternative agents) | Different protocol (shared-memory + window messages), not the OpenSSH agent protocol. Pageant ≥0.78 can expose a named pipe — that path works if configured; native WM_COPYDATA not implemented. |
| 1Password/KeeAgent-specific integrations | Generic protocol support already covers them when they expose `\\.\pipe\openssh-ssh-agent` or `SSH_AUTH_SOCK` (KeeAgent verified live 2026-11-23). No vendor-specific code. |
| `ssh-add`/`ssh-remove`/lock/unlock/constraints (protocol ops 17–23) | Key management belongs to the agent owner (ssh-add, KeePass UI). Client is read-only: list + sign. |
| `SSH_AGENTC_EXTENSION` query / `session-bind@openssh.com` | Forwarding-related extensions; no forwarding. |
| FIDO/security keys (`sk-*`) and `ssh-dss` | Skipped at listing with a debug line. sk-* needs touch/verify round-trips (extension protocol); DSA is obsolete. |
| Cygwin/MSYS `SSH_AUTH_SOCK` socket files | Not AF_UNIX sockets on Windows; resolver rejects with actionable error (unset the variable or point at a pipe). WSL agents likewise need a pipe bridge (e.g. npiperelay) — external tooling, not client code. |
| Windows AF_UNIX agent sockets | Supported by the resolver/transport when `SSH_AUTH_SOCK` is a real AF_UNIX path, but untested live (no such agent on the rig machine). |
| Agent confirmation prompts (KeeAgent confirm-on-use) | The sign request blocks until the user answers the agent owner's GUI dialog; our 5 s I/O timeout then degrades to auth failure + fallback. No client-side confirmation UI (the dialog belongs to the agent owner). |

## Environment findings (2026-11-23, rig machine)

- `ssh-agent` Windows service: Stopped/Disabled, yet
  `\\.\pipe\openssh-ssh-agent` is LIVE — owned by KeePass/KeeAgent. Spec §1
  environment isolation confirmed: pipe name ≠ service identity.
- `ssh-add <key>` against this pipe blocks indefinitely (KeeAgent GUI
  confirmation; headless probe cannot answer). Therefore rig
  `agent-system-listing` is READ-ONLY; live sshd agent auth is proven by
  `agent-custom-pipe` (in-proc agent with the real rig key + SSH_AUTH_SOCK
  override). Spec §5 "ssh-add into the service" is not executable on this
  machine without interactive GUI approval.
- `ssh-add.exe` is not on PATH; full path `C:\Windows\System32\OpenSSH\`.
- pwsh native-argument gotcha: `-N '""'` passes literal quotes → key
  passphrase becomes `""`. Use `-P '""'`-style verification (`ssh-keygen -y`)
  to detect; rig key passphrase is `testbash`.

## Behavioral notes (implemented, worth knowing)

- Agent method is offered FIRST (OpenSSH parity). On machines with a loaded
  personal agent this changes auth order for existing profiles; opt out with
  `-o IdentityAgent=none` (persisted per profile). Rig scenarios pin `none`
  for determinism.
- Old agents ignoring RSA SHA-2 flags return `ssh-rsa` signatures; logged at
  level 1 and passed through — the server rejects them and the next
  algorithm/key is tried (no silent SHA-1 request downgrade).
- Agent connection lifetime = SSH session lifetime (one pipe connection per
  connect; disposed after the SSH client).

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.