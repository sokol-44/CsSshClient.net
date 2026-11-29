# 0.1.2 Task List — Debug & Verbose Logging

Plan: `plan.md` (this dir). Source spec: `docs/project-prompts/0.1.2-debug.md`.
Gates per task: `dotnet build LightSshClient.slnx -c Debug` then
`dotnet test LightSshClient.slnx --no-build` (0 warnings, all green).
Commit per task: `Milestone 0.1.2 - T<N> <summary>`.

## T1: Core logging hub

**Description:** BCL-only `DiagnosticLevel` enum (Off/Basic/Detailed/Trace =
0–3) + static `DebugLog` hub in `LightSshClient.Core.Services`: `Level`
property, multicast sink registration (`AddSink`/`RemoveSink`), default
stderr sink with `debugN: ` prefix, `Emit(level, message)` filtering +
never-throwing dispatch. Spec §3: stderr default, consistent prefix,
structured context is the caller's job.

**Acceptance criteria:**
- [x] Level filter: Emit below Level produces nothing; ≥ Level reaches sinks
- [x] Default sink writes `debug1: …`/`debug2: …`/`debug3: …` to stderr (Console.Error)
- [x] Sink exception swallowed (session unaffected); thread-safe add/remove/emit
- [x] ≥6 unit tests in new/existing Core test project

**Findings (2026-11-22):** `DebugLogTests` (8). Per-sink isolation: Emit walks
`GetInvocationList()` so a throwing sink neither propagates nor starves later
sinks. `RemoveSink` null-coalesces back to the stderr default (CS8601 otherwise).
xUnit1031: concurrent test must `await Task.WhenAll(...).WaitAsync(ct)`, not
`Task.WaitAll`. Core 23/23.

**Dependencies:** none. **Files:** `Core/Services/DebugLog.cs`,
`Core/Services/DiagnosticLevel.cs`, `tests/LightSshClient.Core.Tests/DebugLogTests.cs`. **Scope:** S.

## T2: Session + TOFU lifecycle events

**Description:** Emit spec A–F/H events from `SshNetSession` and
`KnownHostsVerifier` (level in parens): resolved host:port/user + client
version (1), auth methods configured (2), key file load attempt count —
never the passphrase (1/2), keyboard-interactive prompt *text* + attempt
index (2), password method selected (1), connect success/failure reason (1),
shell/PTY request cols×rows TERM (2), window-change (2), disconnect reason +
graceful-disconnect path (1), TOFU outcome matched/first-use/mismatch +
fingerprint + decision (1). SSH.NET-internal events (banners, KEX lists,
ciphers, disconnect codes) arrive via T3 — do not duplicate them here.

**Acceptance criteria:**
- [x] Every listed event emitted at its level with host:port context
- [x] Secret-redaction test: password/passphrase/user-response values never appear in captured output at level 3
- [x] Existing Ssh tests unchanged and green; ≥6 new tests

**Findings (2026-11-22):** `SessionDiagnosticsTests` (9). Keyboard-interactive
prompt logging lives in `AuthenticationPromptBridge.Respond` (the testable
seam), bounded to MaxPromptLength like the UI display. Password-method
selection + cancel logged in `PromptPasswordAuthenticationMethod.Authenticate`
(cancel path throws before touching the session → `Authenticate(null!)` is a
valid offline test). Ssh test assembly runs serially
(`AssemblyInfo.cs` CollectionBehavior) because DebugLog is process-wide static.
Ssh 52/52.

**Dependencies:** T1. **Files:** `Ssh/SshNetSession.cs`,
`Ssh/KnownHostsVerifier.cs`, `tests/LightSshClient.Ssh.Tests/SessionDiagnosticsTests.cs`. **Scope:** M.

## T3: SSH.NET ILogger bridge

**Description:** `SshDiagnostics.Enable(DiagnosticLevel)` in `Ssh`: sets
`DebugLog.Level` and calls `SshNetLoggingConfiguration.InitializeLogging`
with an adapter `ILoggerFactory` mapping Information→1, Debug→2, Trace→3,
Warning/Error/Critical→1 (failures visible at any enabled level). Category
filter: only `Renci.SshNet.*`. `Disable()` restores NullLoggerFactory +
Level Off. Structured templates rendered with their arguments (no secrets
in SSH.NET templates — verified by string scan, T3 test pins the mapping).

**Acceptance criteria:**
- [x] Enable(2) routes an SSH.NET Information log to debug1, Debug→debug2, Trace→debug3
- [x] Warning/Error reach sinks at level ≥1
- [x] Disable() detaches (no further output); idempotent Enable/Disable
- [x] ≥5 tests using a fake ILogger write through the adapter

**Findings (2026-11-22):** `SshDiagnosticsTests` (7). Adapter =
`SshNetLoggerFactory : ILoggerFactory` (factory IS the provider); category
filter `Renci.SshNet*`; exceptions appended type+message. Explicit
`Microsoft.Extensions.Logging.Abstractions 8.0.3` PackageReference (same
version SSH.NET depends on). SSH.NET `LoggerFactory` property is internal —
wiring test uses reflection. RigProbe `RIG_DEBUG=1|2|3` env enables
diagnostics for any scenario. Ssh 59/59.

**Dependencies:** T1. **Files:** `Ssh/SshDiagnostics.cs`,
`Ssh/SshNetLoggerAdapter.cs`, `tests/LightSshClient.Ssh.Tests/SshDiagnosticsTests.cs`. **Scope:** M.

## Checkpoint A (after T1–T3)
- [x] Build 0 warnings; all tests green
- [x] Rig smoke: RigProbe connect with `SshDiagnostics.Enable(Trace)` shows banners/KEX/auth lines, session still PASSes

**Smoke evidence (2026-11-22):** `RIG_DEBUG=3 password-auth` PASS; stderr shows
server banner (OpenSSH_10.0p2), strict-kex, mlkem768x25519-sha256 KEX,
aes128-ctr/hmac-sha2-256 cipher creation, TOFU first-use + decision, password
auth selection, pty-req 80x24, graceful SSH_MSG_DISCONNECT + socket teardown.
No secrets in any line.

## T4: Desktop bootstrap + diagnostics window

**Description:** `Program.Main` parses env `LIGHTSSH_DEBUG=1|2|3` (CLI
flags come in 0.1.3) → `SshDiagnostics.Enable`. New read-only diagnostics
window (PuTTY Event Log equivalent): ring buffer ≤5000 lines, level
selector, Clear, auto-scroll toggle; opened from MainWindow toolbar/menu.
`DiagnosticsViewModel` subscribes a hub sink, batches lines via
DispatcherTimer (~100 ms) — never Post per line. Window close removes sink.

**Acceptance criteria:**
- [x] Env var enables logging before first connect; invalid values ignored (Off)
- [x] VM: level change updates hub; ring buffer bounded; Clear empties; sink removed on dispose
- [x] ≥6 headless/VM tests; existing Desktop tests green

**Findings (2026-11-22):** `DiagnosticsViewModelTests` (9). VM→View boundary:
MainWindowViewModel raises `DiagnosticsRequested`; MainWindow.axaml.cs owns
the singleton DiagnosticsWindow (Ctrl+Shift+D / 🛈 toolbar button).
`DiagnosticsBootstrap.ApplyFromEnvironment` strict "1"|"2"|"3" match.
Pending queue AND visible ring both bounded to 5000. Desktop needed
`Properties/AssemblyInfo.cs` InternalsVisibleTo for the internal Flush seam.
Desktop 46/46.

**Dependencies:** T1–T3. **Files:** `Desktop/Program.cs`,
`Desktop/ViewModels/DiagnosticsViewModel.cs`, `Desktop/Views/DiagnosticsWindow.axaml(.cs)`,
`Desktop/ViewModels/MainWindowViewModel.cs` (open command), `tests/…Desktop.Tests/DiagnosticsViewModelTests.cs`. **Scope:** M.

## T5: Rig scenario + gap register

**Description:** RigProbe `debug-events` scenario: enable level 3, connect
to rig, run `echo`, disconnect; assert captured sink contains version
banner, KEX line, host-key decision, auth success, disconnect reason; assert
rig password never appears. Write `docs/todo/todo-debug.md`: spec events NOT
implementable on current stack (packet SSH_MSG trace, window-adjust,
channel IDs/EOF/exit-status, agent enumeration → 0.1.4, port forwarding /
proxy / config files / `-b` bind → not implemented per architecture scope).

**Acceptance criteria:**
- [x] `debug-events` PASS live; full rig suite green
- [x] `docs/todo/todo-debug.md` lists every spec §2 item not covered, with reason

**Findings (2026-11-22):** rig password EQUALS username ("testbash") — a
substring redaction check on it is a false positive. Probe instead fails a
second auth with a unique wrong secret (`WrongPass-<guid>`) and asserts that
value never reaches the log. Scenario asserts 10 lifecycle stages (A–H) +
redaction. Rig 32/32.

**Dependencies:** T2, T3. **Files:** `tools/RigProbe/Program.cs`,
`docs/todo/todo-debug.md`. **Scope:** S.

## Checkpoint B (after T4–T5)
- [x] Rig suite green incl. debug-events; Desktop tests green

## T6: Release wrap-up

**Description:** `<Version>` → 0.1.2 in Directory.Build.props; README +
AGENTS Current State + docs/usage.md (diagnostics window, env var) +
docs/README.md index; Serena memories (`task_completion`, `core`,
`test_environment`); Release build + tests; commit; tag `v0.1.2`.

**Acceptance criteria:**
- [x] Debug + Release 0 warnings; all tests green both configs; rig green
- [x] Docs/memories current; tag created

**Findings (2026-11-22):** Version 0.1.2 (user designation; spec 07 would call
new capability MINOR pre-1.0 — additive-only, default Off, recorded in plan.md).
Suite 333/333 Debug+Release (23 Core + 59 Ssh + 205 Terminal + 46 Desktop);
rig 32/32. README/AGENTS/usage/docs index + Serena memories updated.

**Dependencies:** all. **Scope:** S.