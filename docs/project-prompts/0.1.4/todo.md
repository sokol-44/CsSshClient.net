# 0.1.4 Task List — Windows OpenSSH Agent Support

Plan: `plan.md` (this dir). Source spec: `docs/project-prompts/0.1.4-add-agents.md`.
Gates per task: `dotnet build LightSshClient.slnx -c Debug` then
`dotnet test LightSshClient.slnx --no-build` (0 warnings, all green).
Commit per task: `Milestone 0.1.4 - T<N> <summary>`.

## T1: Agent endpoint + transport + protocol client

**Description:** `Ssh/Agent/AgentEndpoint.cs` (pure resolver per plan),
`AgentConnection.cs` (uint32 BE framing, 256 KB cap, serialized
request/response, 2 s connect / 5 s I/O timeouts, Stream seam),
`SshAgentClient.cs` (ListIdentities, Sign with RSA SHA-2 flags, FAILURE
handling, key-type filter). Mock-pipe unit tests: happy framing, busy
retry, FILE_NOT_FOUND, malformed length (0 / >max), partial reads,
truncated answers, FAILURE, resolver theories (SSH_AUTH_SOCK pipe/unix/
unset/cygwin).

**Acceptance criteria:**
- [x] Resolver: SSH_AUTH_SOCK precedence, Windows default pipe, Unix unset error
- [x] Framing rejects malformed lengths; partial reads handled
- [x] Pipe-not-found → actionable error (Get-Service hint), no crash
- [x] ≥15 tests; every happy path paired with unhappy

**Findings (2026-11-23):** `AgentProtocolTests` (24). GOTCHA:
`NamedPipeClientStream.CanTimeout=false` — Read/WriteTimeout throw
InvalidOperationException; I/O budget enforced via async Write/Read +
CancellationTokenSource(5 s) per request (blocking GetResult on the auth
worker). `Connect(ms)` already retries ERROR_PIPE_BUSY internally.
Wedged-agent timeout test ~5 s. Ssh 90/90.

**Dependencies:** none. **Files:** `Ssh/Agent/*`,
`tests/LightSshClient.Ssh.Tests/Agent*Tests.cs`. **Scope:** M.

## T2: Auth integration

**Description:** `AgentPrivateKeySource : IPrivateKeySource, IDisposable` +
`AgentHostAlgorithm : HostAlgorithm` (Sign → agent; Data = blob;
VerifySignature false). `SessionProfile.IdentityAgent` (null default /
"none" / path; persisted). `SshNetSession.BuildConnectionInfo`: agent first
when enabled, graceful skip on unreachable/empty; source disposed with
session. Diagnostics level 1/2 per plan; no secrets.

**Acceptance criteria:**
- [x] Agent → keyfile → kbd-interactive → password order
- [x] Unreachable agent falls through (connect still succeeds offline path)
- [x] IdentityAgent=none disables; custom path honored
- [x] Round-trips JsonSessionStorage; legacy files load
- [x] ≥8 tests incl. unhappy

**Findings (2026-11-23):** `AgentAuthIntegrationTests` (8, in-proc pipe agent
double). SSH.NET ClientAuthentication does NOT catch exceptions from auth
methods → `AgentAuthenticationMethod` subclass converts SshAgentException to
Failure (base always Signs BEFORE SendMessage — no orphaned USERAUTH reply).
Explicit IdentityAgent beats SSH_AUTH_SOCK. GOTCHA: dev machine has a LIVE
agent pipe (KeeAgent) → default-on agent prepends publickey in offline tests;
SessionDiagnostics/CipherPreference tests now pin IdentityAgent=none.
Suite 426/426.

**Dependencies:** T1. **Files:** `Ssh/Agent/AgentPrivateKeySource.cs`,
`Core/Models/SessionProfile.cs`, `Ssh/SshNetSession.cs`, tests. **Scope:** M.

## T3: CLI + Desktop flow-through

**Description:** `-o IdentityAgent=none|SSH_AUTH_SOCK|<path>` whitelist
extension (parser + usage text); `CommandLineOptions.IdentityAgent` →
profile; QuickConnectViewModel field (not in form UI, like Ciphers).
Checkpoint A: build+tests green; `-o IdentityAgent=nope` behavior decided
(treated as endpoint path → graceful skip at connect, NOT parse error —
OpenSSH parity).

**Acceptance criteria:**
- [x] Parser accepts IdentityAgent values; later -o wins; flags unaffected
- [x] CLI → profile → session path tested headless
- [x] ≥5 new tests; existing suites green

**Findings (2026-11-23):** IdentityAgent=SSH_AUTH_SOCK maps to null (default
resolution); sentinel bool distinguishes "not given" from explicit default.
Arbitrary path values accepted at parse time (OpenSSH parity) — unreachable
endpoint degrades gracefully at connect, not a parse error. Suite 430/430.

**Dependencies:** T1, T2. **Files:** `Core/CommandLine/*`,
`Desktop/ViewModels/*`, tests. **Scope:** S.

## Checkpoint A
- [x] Build 0 warnings; all tests green
- [x] Smoke: `-o IdentityAgent=none -V` ok; usage shows IdentityAgent

## T4: Rig scenarios + gap register

**Description:** RigProbe: `agent-custom-pipe` (in-proc agent server with
real rig key on random pipe, SSH_AUTH_SOCK override, live sshd publickey
auth, asserts agent path via debug sink), `agent-system-listing` (READ-ONLY
default-pipe listing — plan adjusted: ssh-add hangs on this machine's
KeeAgent confirmation dialog, headless cannot answer), `agent-fallback`
(dead SSH_AUTH_SOCK → password auth succeeds). `docs/todo/todo-agents.md`:
forwarding/-A, Pageant WM_COPYDATA, sk-/dss keys, extension query,
ssh-add UI, Cygwin sockets.

**Acceptance criteria:**
- [x] 3 scenarios PASS live; full rig suite green (36/36)
- [x] Gap register covers spec items not implemented
- [x] System agent untouched (read-only scenario; no key added/removed)

**Findings (2026-11-23):** `RealKeyAgentServer` in RigProbe serves REAL
SSH.NET private-key crypto over the agent protocol (rig ed25519, passphrase
`testbash` stays in-proc). agent-custom-pipe asserts: 0 secret prompts,
endpoint+listing logged, "agent: signed with ssh-ed25519", server SignCount>0.
GOTCHA: `ssh-add` to the live pipe (KeeAgent) blocks indefinitely on a GUI
confirmation → system scenario is listing-only (spec §5 ssh-add integration
not executable headless here; documented). All other rig scenarios pin
IdentityAgent=none (default-on agent would offer personal KeeAgent keys).
pwsh `-N '""'` passes literal quotes → passphrase `""` (ssh-keygen -y -P
verifies). Rig 36/36.

**Dependencies:** T2, T3. **Files:** `tools/RigProbe/*`,
`docs/todo/todo-agents.md`. **Scope:** M.

## Checkpoint B
- [x] Rig suite green; agent state untouched

## T5: Release wrap-up

**Description:** Version 0.1.4; README/AGENTS/usage (agent section)/docs
index; Serena memories; Release build+tests; commit; tag v0.1.4.

**Acceptance criteria:**
- [x] Debug + Release 0 warnings; all tests green both configs; rig green
- [x] Docs/memories current; tag created

**Findings (2026-11-23):** Suite 430/430 Debug+Release (71 Core + 98 Ssh +
205 Terminal + 56 Desktop); rig 36/36. README/AGENTS/usage (agent section +
IdentityAgent CLI) + docs index + Serena memories updated. -V prints 0.1.4.0.

**Dependencies:** all. **Scope:** S.

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.