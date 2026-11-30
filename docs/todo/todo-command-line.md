# Command-Line Gap Register (0.1.35)

Spec: `docs/project-prompts/0.1.3-add-command-line.md` (16 shared OpenSSH/Dropbear switches).
Implemented: `-l -p -i` (repeatable, 0.1.33) `-c -L -R -D -g` (0.1.34)
`-o -v/-vv/-vvv -V`, positional `[user@]host`, `--`. `-o` keys: HostName, Port,
User, IdentityFile, IdentitiesOnly, Ciphers, KexAlgorithms, MACs,
HostKeyAlgorithms, ExitOnForwardFailure, Compression, StrictHostKeyChecking,
IdentityAgent, KeepAlive, ConnectTimeout, Answerback, ProxyJump.
Parser: `src/CsSshClient.Core/CommandLine/CommandLineParser.cs`.
Unsupported switches FAIL FAST (stderr + exit 2) — never silently ignored.

## Recognized but not implemented (feature gaps)

| Switch | Meaning | Reason / deferred to |
| --- | --- | --- |
| `-A` | agent forwarding | Agent authentication exists (0.1.4); forwarding the agent channel is not implemented (`docs/todo/todo-agents.md`). |
| `-b <addr>` | global local bind address | Use the optional `[bind:]` prefix on `-L`/`-R`/`-D` instead (0.1.34). |
| `-f` | fork/background after auth | GUI client — no background mode; no exec/forwarding to pair with. |
| `-N` | no shell/command | GUI terminal always opens a shell; nothing else to keep alive. |
| `-s` | subsystem request (sftp) | 0.1.35 ships SFTP via the in-app panel (`FileTransferService` uses SSH.NET's `SftpClient`, not the SSH subsystem channel); no CLI switch. |
| `-T` | disable PTY | GUI terminal always allocates a PTY. |
| `-t` | force PTY | PTY is always allocated; flag would be a no-op → rejected explicitly. |

## Positional remote command (spec edge-case note 1)

OpenSSH treats args after `<host>` as a remote command. This client has no
exec support, so trailing arguments are rejected with an error naming this
file. Switch scanning stops at the host / `--` as specified.

## `-o` option keys

Supported: `HostName`, `Port`, `User`, `IdentityFile` (repeatable),
`IdentitiesOnly=yes|no`, `Cipher`/`Ciphers`, `KexAlgorithms`, `MACs`,
`HostKeyAlgorithms` (0.1.33), `ExitOnForwardFailure=yes|no` (0.1.34),
`Compression=none|zlib@openssh.com|zlib` (0.1.17),
`StrictHostKeyChecking=ask|accept-new` (both map to TOFU prompting),
`IdentityAgent`, `KeepAlive`, `ConnectTimeout`, `Answerback`, `ProxyJump` (0.1.11).
Rejected explicitly:
- `StrictHostKeyChecking=no` — would disable host-key verification (security).
- `ForwardAgent`, `BindAddress`, etc. — features not implemented; unknown keys
  exit 2 rather than being ignored.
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

## Port forwarding (0.1.34)

`-L`/`-R` take `[bind:]port:host:hostport`; `-D` takes `[bind:]port` (SOCKS).
Switches are repeatable and specs are offered in declaration order. Empty bind
= loopback-only (safe default); `-g` opts into non-loopback binds, subject to
server `GatewayPorts` policy. Listen port `0` asks the OS/server to allocate a
port (local/dynamic `BoundPort` is read back). IPv6 bracket literals are
rejected explicitly rather than mis-parsed. `-o ExitOnForwardFailure=yes`
aborts the connection if a forward cannot start.

## File transfer (0.1.35)

SFTP/SCP are exposed as the in-app flat transfer panel (status-bar **SFTP**
button), **not** as CLI switches. `-s` (subsystem) and `-f` (fork) stay
recognized-but-unsupported and exit 2. Transfer settings
(`transferTimeoutSeconds`, `transferBufferSize`) are profile JSON fields only;
no new CLI flags. Remote commands after the host remain rejected.

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.
