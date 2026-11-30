# Command-Line Gap Register (0.1.3)

Spec: `docs/project-prompts/0.1.3-add-command-line.md` (16 shared OpenSSH/Dropbear switches).
Implemented: `-l -p -i` (repeatable, 0.1.33) `-c -o -v/-vv/-vvv -V`, positional
`[user@]host`, `--`. `-o` keys: HostName, Port, User, IdentityFile,
IdentitiesOnly, Ciphers, KexAlgorithms, MACs, HostKeyAlgorithms, Compression,
StrictHostKeyChecking, IdentityAgent, KeepAlive, ConnectTimeout, Answerback,
ProxyJump.
Parser: `src/CsSshClient.Core/CommandLine/CommandLineParser.cs`.
Unsupported switches FAIL FAST (stderr + exit 2) — never silently ignored.

## Recognized but not implemented (feature gaps)

| Switch | Meaning | Reason / deferred to |
| --- | --- | --- |
| `-A` | agent forwarding | Agent authentication exists (0.1.4); forwarding the agent channel is not implemented (`docs/todo/todo-agents.md`). |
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

Supported: `HostName`, `Port`, `User`, `IdentityFile` (repeatable),
`IdentitiesOnly=yes|no`, `Cipher`/`Ciphers`, `KexAlgorithms`, `MACs`,
`HostKeyAlgorithms` (0.1.33), `Compression=none|zlib@openssh.com|zlib` (0.1.17),
`StrictHostKeyChecking=ask|accept-new` (both map to TOFU prompting),
`IdentityAgent`, `KeepAlive`, `ConnectTimeout`, `Answerback`, `ProxyJump` (0.1.11).
Rejected explicitly:
- `StrictHostKeyChecking=no` — would disable host-key verification (security).
- `ForwardAgent`, `ExitOnForwardFailure`, `BindAddress`, etc. — features not
  implemented; unknown keys exit 2 rather than being ignored.
- Invalid algorithm names are rejected by the transport before connecting
  (`-o KexAlgorithms=`, `-o MACs=`, `-o HostKeyAlgorithms=`, `-c`).

## Divergent flags (spec note 4)

`-y` (Dropbear auto-accept host keys), `-J`/`-K`/`-I` (tool-specific): not
implemented; unknown-switch error. Auto-accepting host keys conflicts with
the TOFU security policy regardless of tool parity.

## Precedence (implemented, spec note 3)

Explicit flags (`-l/-p/-c`) > positional `user@` (user only) > `-o` values >
defaults. Later `-o` wins over earlier `-o`. Multiple `-i` / `IdentityFile`
**accumulate in offer order** (0.1.33) and map to `SessionProfile.IdentityFiles`;
the first path also fills the legacy `PrivateKeyPath` field. Agent keys are
offered first unless `IdentitiesOnly=yes`.

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.
