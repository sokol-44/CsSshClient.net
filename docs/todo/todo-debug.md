# Debug/Verbose Gap Register (0.1.2)

Spec: `docs/project-prompts/0.1.2-debug.md` §2. Implemented events live in
`SshNetSession`/`KnownHostsVerifier`/`AuthenticationPromptBridge`/
`PromptPasswordAuthenticationMethod` (own code) plus SSH.NET internal logs
bridged by `SshDiagnostics` (banner, KEX offers, cipher/MAC creation,
strict-kex, disconnect codes, session teardown). This file lists spec items
NOT covered, with reasons. Live evidence: RigProbe `debug-events` scenario.

## Not implementable on the current stack (SSH.NET 2026.0.1 surface)

| Spec item | Level | Reason |
| --- | --- | --- |
| H: packet-level `SSH_MSG_*` send/receive trace (type + seq/length) | 3 | SSH.NET has no packet hook; internal logs stop at "Creating cipher"/"Performing KEX". Would require a transport fork or socket-level tap (out of PATCH scope). |
| H: `SSH_MSG_CHANNEL_WINDOW_ADJUST` / flow-control events | 3 | Not logged by SSH.NET internals (string-scan verified: no template). |
| G: channel open/close/EOF, channel IDs, `exit-status`/`exit-signal` | 2 | ShellStream hides channel events; SSH.NET logs none of them. |
| D: mid-session rekey trigger + reason (data/time limit) | 1–2 | SSH.NET logs "Performing … key exchange" on rekey but not the trigger reason. Partially covered (the KEX line reappears). |
| F: server's accepted-method list (`publickey,password,…` from USERAUTH_FAILURE) | 2 | Not exposed/logged by SSH.NET; we log our configured order instead. |
| F: per-key server accept/reject response, remaining `MaxAuthTries` | 2 | SSH.NET aggregates into one auth exception; no per-attempt log. |
| F: `ssh-userauth` service-request accepted | 2 | No internal log template. |
| C: local identification string sent; pre-auth banner text | 1 | SSH.NET logs the server version only; client ident + SSH_MSG_USERAUTH_BANNER text not logged. |
| B: DNS resolution attempts / resolved IPs | 1 | SSH.NET logs "Initiating connection to 'Unspecified/host:port'" — resolution detail not exposed. |
| H: keepalive probe sent/response/missed | 2–3 | Only "Error sending keepalive message" exists; success probes are silent. Config (15 s interval) logged by our code. |

## Feature not implemented in the client (architecture scope)

| Spec item | Reason / where tracked |
| --- | --- |
| A: config files loaded, CLI-vs-config overrides | No config file support; CLI arrives in 0.1.3 (`docs/project-prompts/0.1.3-add-command-line.md`). |
| A: proxy/jump command | Proxy/jump hosts out of scope (`.opencode/instructions/architecture.md`). |
| B: local bind address `-b` | Not implemented; no bind-address option in SessionProfile. |
| F: agent connection status + agent key enumeration | SSH agent support is 0.1.4 (`docs/project-prompts/0.1.4-add-agents.md`). |
| G: `-L`/`-R`/`-D` port forwarding listeners | Out of scope (architecture rule: no forwarding). |
| G: `sftp` subsystem / `exec` requests | Out of scope (no SFTP browser; shell-only client). |

## Deliberate deviations (recommended actions, user directive)

- Verbosity selection in 0.1.2: env `LIGHTSSH_DEBUG=1|2|3` + diagnostics-window
  level selector; `-v/-vv/-vvv` CLI flags land in 0.1.3.
- GUI surface: read-only diagnostics window (PuTTY Event Log equivalent) in
  addition to stderr - the Desktop app is WinExe, stderr is invisible in
  normal GUI use.
- Warning/Error/Critical from SSH.NET map to level 1 so failures surface at
  any enabled verbosity.

## 0.1.40 crash-diagnostics gaps (still open)

| Item | Reason / next step |
| --- | --- |
| In-process native minidump (`MiniDumpWriteDump`) | A native AV never runs managed code; writing a dump from a corrupt process is unreliable without a helper process. Use procdump/WER (`dev.ps1 dump-capture`). |
| App-side tools config (`%APPDATA%\CsSshClient\config.json` loader, in-app capture action) | 0.1.40 has no app-side external-tool consumer; an untested speculative loader is deferred until a feature needs it. |
| Log rotation/pruning and dump retention | No policy in the repo; WER `DumpCount` bounds its own folder, `tools/.dumps` is gitignored, manual cleanup via existing dev commands. |
| macOS/Linux native dump recipe | Native tooling is Windows-only in scope; `lldb`/`dotnet-dump` recipes not written. |
| Avalonia swallowed render exceptions | Captured only if `LogToTrace()` output reaches `Trace` in Release; if it proves empty, add a todo entry here rather than Avalonia log plumbing. |
