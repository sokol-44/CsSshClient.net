# Implementation Plan: 0.1.2 — Debug & Verbose Logging

Source spec: `docs/project-prompts/0.1.2-debug.md` (user prompt; generated files live here).
Governing base specs (linked, not copied — PATCH-style dir per 07 erratum):
[00-architecture](../0.1.0/00-architecture-and-boundaries.md) ·
[01-contracts](../0.1.0/01-core-contracts.md) ·
[02-ssh-ppk](../0.1.0/02-ssh-and-ppk-spec.md) ·
[04-ui-mvvm](../0.1.0/04-avalonia-ui-and-mvvm.md) ·
[06-testing](../0.1.0/06-testing-and-verification.md) ·
[07-versioning](../0.1.0/07-versioning-and-spec-schema.md).
Task list: `docs/prompt/0.1.2/todo.md`. Unimplemented-feature register:
`docs/todo/todo-debug.md` (user-designated).

## Overview

Add progressive debug/verbose diagnostics (levels 1–3, `debug1:/2:/3:`
prefixes) for **already-implemented features only**: connection lifecycle,
version banners, KEX negotiation, host-key verification, auth flow, shell/PTY,
resize, keepalive config, disconnect reasons. Two emission sources:
our own `SshNetSession`/`KnownHostsVerifier` events, and SSH.NET's internal
`ILogger` logs bridged via `SshNetLoggingConfiguration.InitializeLogging`.
Output: stderr sink (spec §3) + in-app read-only diagnostics window
(PuTTY Event Log equivalent — the app is WinExe, stderr is invisible in
normal GUI use). Secrets never logged at any level.

## Reconnaissance facts (verified 2026-11-22)

- SSH.NET 2026.0.1 exposes `SshNetLoggingConfiguration.InitializeLogging(ILoggerFactory)`
  (Microsoft.Extensions.Logging.Abstractions, already a transitive dependency).
  Internal log templates (UTF-16 string scan of the DLL): `Server version
  '{ServerIdentification}'`, `Performing {KeyExchangeAlgorithm} key exchange`,
  `Host key algorithm: we/they offer`, `Encryption/MAC/Compression … we/they
  offer` (full KEX lists = spec D level 2), `Creating {Server,Client}Encryption
  cipher`, `Enabling strict key exchange extension`, `Disconnect received:
  {ReasonCode} {MessageDescription}`, `Disconnecting session`,
  `Error sending keepalive message`. **No** packet-level SSH_MSG trace,
  window-adjust, channel-ID, exit-status, or auth-state logs → gaps register.
- `SshNetSession` already has all lifecycle seams: `ConnectAsync`,
  `BuildConnectionInfo` (auth method list), `LoadKeyWithPassphrasePrompt`
  (attempt count), `OnAuthenticationPrompt`, `OnHostKeyReceived`,
  `ResizeTerminal`, `RaiseDisconnected`, `DisposeCoreAsync`.
- `KnownHostsVerifier.VerifyAsync` has the TOFU decision matrix (matched /
  first-use / mismatch) — spec E events map 1:1.
- Core is **BCL-only** (zero NuGet) → logging hub must be a hand-rolled
  `DebugLog` static (level + sink), not Microsoft.Extensions.Logging types.
  The ILogger bridge lives in `Ssh` (which may reference the abstractions).
- Desktop is `WinExe` (no console); composition root `App.axaml.cs`,
  `MainWindowViewModel` + tab VMs exist; headless test infra present.
- Verbosity selection: CLI `-v/-vv/-vvv` arrives in 0.1.3; for 0.1.2 the
  equivalent is env var `LIGHTSSH_DEBUG=1|2|3` + the diagnostics-window
  level selector (recommended action per user directive).

## Architecture decisions

- **Hub in Core** (`DebugLog` static, BCL-only): `Level` (0=Off…3=Trace),
  replaceable `Sink` (`Action<int,string>`), default sink = stderr with
  `debugN: ` prefix; `Emit` filters by level, formats once, never throws
  (sink exceptions swallowed — diagnostics must not break sessions).
  Thread-safe (sink swap under lock; emission lock-free read).
- **Two emission paths, one hub**: our code calls `DebugLog.Emit`;
  SSH.NET internal logs flow through an `ILoggerProvider` adapter in `Ssh`
  (`SshDiagnostics.Enable(level)` wires both; Information→1, Debug→2,
  Trace→3; Warning/Error→1 so failures always surface at level ≥1).
- **Secret redaction by construction**: only non-secret fields are ever
  passed to Emit (host/port/user, algorithm names, fingerprints, prompt
  *text*, attempt counts, byte counts). No API accepts secrets; regression
  test asserts password/passphrase/response strings never appear in output.
- **UI**: read-only diagnostics window (ring buffer ≤5000 lines, level
  ComboBox, Clear, auto-scroll) opened from MainWindow; subscribes a second
  sink via `DebugLog.AddSink`/`RemoveSink` (hub supports multicast).
  UI thread marshaling via Dispatcher.Post (batched, not per-line flood).
- **Version**: user designated 0.1.2. Spec 07 would classify new capability
  as MINOR pre-1.0, but the change is purely additive (no contract break,
  default Off = zero behavior change) and the user's explicit version
  designation wins (recommended action, recorded here).

## Task list (ordered; details + acceptance in todo.md)

1. T1 Core hub: `DiagnosticLevel`/`DebugLog` + tests.
2. T2 Ssh lifecycle events in `SshNetSession` + `KnownHostsVerifier` + tests.
3. T3 SSH.NET ILogger bridge (`SshDiagnostics`) + level mapping tests.
4. Checkpoint A: build + all tests green; rig smoke (connect with level 3).
5. T4 Desktop: env-var bootstrap + diagnostics window + headless tests.
6. T5 Rig scenario `debug-events` (live connect, assert lifecycle lines,
   assert no secrets) + `docs/todo/todo-debug.md` gap register.
7. Checkpoint B: rig suite green incl. new scenario.
8. T6 Release wrap-up: version 0.1.2, README/AGENTS/usage/docs index,
   Serena memories, commit, tag `v0.1.2`.

## Risks

| Risk | Impact | Mitigation |
|------|--------|------------|
| SSH.NET log flood at level 3 stalls UI | Med | ring buffer + batched Dispatcher posts; level filter at hub |
| Secret leakage via prompt text | High | redaction-by-construction + explicit regression test |
| Sink exceptions break connect | Med | Emit swallows sink exceptions (commented) |
| WinExe stderr invisible | Low | diagnostics window is the primary GUI surface |

## Open questions

None blocking — recommended actions recorded above (env var + window for
verbosity; user-designated 0.1.2 version).