# Command-Line Gap Register (0.1.3)

Spec: `docs/project-prompts/0.1.3-add-command-line.md` (16 shared OpenSSH/Dropbear switches).
Implemented: `-l -p -i -c -o -v/-vv/-vvv -V`, positional `[user@]host`, `--`.
Parser: `src/LightSshClient.Core/CommandLine/CommandLineParser.cs`.
Unsupported switches FAIL FAST (stderr + exit 2) — never silently ignored.

## Recognized but not implemented (feature gaps)

| Switch | Meaning | Reason / deferred to |
| --- | --- | --- |
| `-A` | agent forwarding | SSH agent support arrives in 0.1.4 (`docs/project-prompts/0.1.4-add-agents.md`); forwarding itself out of scope. |
| `-b <addr>` | local bind address | No bind-address support in SessionProfile/SSH.NET connection path used. |
| `-f` | fork/background after auth | GUI client — no background mode; no exec/forwarding to pair with. |
| `-g` | gateway ports (remote→local fwd binding) | No port forwarding (architecture scope). |
| `-L [bind:]port:host:hostport` | local forwarding | Out of scope (`.opencode/instructions/architecture.md`: no forwarding). |
| `-N` | no shell/command | GUI terminal always opens a shell; nothing else to keep alive. |
| `-R [bind:]port:host:hostport` | remote forwarding | Out of scope (no forwarding). |
| `-s` | subsystem request (sftp) | No SFTP/subsystem support (shell-only client). |
| `-T` | disable PTY | GUI terminal always allocates a PTY. |
| `-t` | force PTY | PTY is always allocated; flag would be a no-op → rejected explicitly. |

## Positional remote command (spec edge-case note 1)

OpenSSH treats args after `<host>` as a remote command. This client has no
exec support, so trailing arguments are rejected with an error naming this
file. Switch scanning stops at the host / `--` as specified.

## `-o` option keys

Supported: `HostName`, `Port`, `User`, `Cipher`/`Ciphers`,
`Compression=none` (SSH.NET 2026.0.1 offers no compression),
`StrictHostKeyChecking=ask|accept-new` (both map to TOFU prompting).
Rejected explicitly:
- `StrictHostKeyChecking=no` — would disable host-key verification (security).
- `ForwardAgent`, `ExitOnForwardFailure`, `BindAddress`, `ProxyJump`, etc. —
  features not implemented; unknown keys exit 2 rather than being ignored.
- `Compression=yes` — transport cannot compress; accepting would lie.

## Divergent flags (spec note 4)

`-y` (Dropbear auto-accept host keys), `-J`/`-K`/`-I` (tool-specific): not
implemented; unknown-switch error. Auto-accepting host keys conflicts with
the TOFU security policy regardless of tool parity.

## Precedence (implemented, spec note 3)

Explicit flags (`-l/-p/-c`) > positional `user@` (user only) > `-o` values >
defaults. Later `-o` wins over earlier `-o`. Multiple `-i`: last wins (single
identity file per profile; multi-identity support would need a profile schema
change — deferred).

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.
