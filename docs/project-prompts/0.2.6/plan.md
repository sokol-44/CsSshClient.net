# 0.2.6 Plan - Diagnostics, crash dumps & observability

Version: CsSshClient.net 0.2.6 (diagnostics/observability hardening; no SSH protocol feature expansion).
Current shipped version at plan time: 0.2.5 (`v0.2.5`).
Source work item: `../../../../docs/work-items/20261213-1204-diagnostics-crashdump-observability/` (research q1-q23).

## Goal

Make diagnostics actionable and safe by default: one-click export bundle, bounded log/dump storage, formal crash/hang capture modes, and Release-safe exception capture - built on existing diagnostics code.

## Confirmed decisions (user, resolved)

- Scope now: A + B + C + D(safe/public only) + E(code paths) + F. Must-do Windows; Linux supported but may be untested.
- Build on existing services (`DebugLog`, `SessionDiagnosticsRegistry`, `CrashReport`/`CrashDiagnostics`, `DumpAndExitService`, `DumpDiagnostics`/ManagedThreadDumper, `DiagnosticBundleService`, `dev.ps1 dump-capture`).
- Path rule (B, resolved): config override > dev/repo `tools/.dumps` when repo root detected / dev context > OS user-state dir (`%LOCALAPPDATA%\CsSshClient\logs|dumps` Windows; XDG state Linux). Same for logs and dumps. Packaged/end-user builds never write to `tools/.dumps`. No hardcoded path literals except OS-state fallback rule.
- Config ownership (resolved): dev/repo reads `tools/tools-config.json` + `tools/tools-config.local.json`; production reads `%LOCALAPPDATA%\CsSshClient\tools-config.json` (same schema). Precedence: CLI args > env vars > `tools-config.local.json` > context config > built-in safe defaults.
- Privacy: default redaction/no secrets/no channel payloads/no terminal buffer contents; anonymize host/user identifiers in exports; re-sanitize on export. Native memory dumps (`.dmp`/core) opt-in only with explicit warning.
- Modes (resolved): `--watchdog-timeout <sec>` (0/absent disables; monitors startup+close), `--crash-dump`, `--dump-dir <path>`. `crashDumpMode`: `off|managed|native|managed+native`. Exit codes: watchdog timeout `10`, crash/dump-triggered fatal path `11` (document; keep script compatibility if needed). IPC: `Global\CsSshClient_DumpAndExit` + Unix SIGUSR1.
- Config/deps: `tools-config*.json` schema owns diagnostics settings; `Core` BCL-only where possible; dev deps may be constrained, prod supports all platforms. `Microsoft.Extensions.TimeProvider.Testing` allowed for tests.
- `just` / `tools/dev.ps1` remain the base command surface.
- Verification required before done: Debug build clean + Core/Ssh/Desktop tests passing; child-process/watchdog/dump-artifact tests included where feasible. Manual smoke optional. Linux: code+unit tests+Windows verification is enough for 0.2.6.

## Scope

### A. Diagnostic bundle export (Desktop UI + Core service)

- [ ] Extend `DiagnosticBundleService` (currently minimal zip of name/content pairs) into a bounded, privacy-safe exporter:
  - `manifest.json` (schema version, app/version/runtime/OS/arch, debug level flags, logical paths, privacy attestation, entry hashes/sizes/timestamps).
  - `snapshot.json` (secret-free runtime/session/UI state: session count/states/stages, selected tab metadata anonymized, forwarding/SFTP status, negotiated algo names only if available via safe public API, dump readiness flags).
  - `ring-buffer-tail.log` (sanitized `DebugLog` tail, including not-yet-flushed entries).
  - `logs/` rotated `debuglog-*.log` files (re-sanitized line-by-line on export).
  - `dumps/` ClrMD `dump-*.txt` reports (re-sanitized on export).
  - `native-dumps/` (`.dmp`/`coredump.*`) only when `IncludeNativeDumps` is explicitly enabled.
- [ ] Use BCL (`System.IO.Compression`, `System.Text.Json`, `System.Security.Cryptography`) in Core; no new Core NuGet.
- [ ] Read source files with `FileShare.ReadWrite | FileShare.Delete`; tolerate missing/locked files with manifest warnings, not export failure.
- [ ] Compute SHA-256 per entry; write manifest last.
- [ ] Wire Desktop UI action (Diagnostics window/menu): "Export Diagnostic Bundle..." (save picker), unchecked "Include native crash dumps (.dmp/core) - may contain sensitive memory" option + warning, status/result, "Open diagnostics folder".
- [ ] Export runs off UI thread (`Task.Run` + `ConfigureAwait(false)` in Core); no UI freeze.

### B. Retention + rotation + path/config

- [ ] Define config model in `tools-config*.json` (`diagnostics` block): log dir, dump dir, max log files/bytes/age, max text dumps/age, max native dumps/age, ring-buffer size, bundle defaults, mode defaults. No hardcoded limits/paths.
- [ ] Implement config loader (shared by app and tools where practical) with deterministic precedence (resolved): CLI args > env vars > `tools-config.local.json` > context config (`tools/tools-config.json` in dev/repo, `%LOCALAPPDATA%\CsSshClient\tools-config.json` in production) > built-in safe defaults. Path resolution: config override > repo-root/dev `tools/.dumps` > OS user-state dir (`%LOCALAPPDATA%\CsSshClient\logs|dumps` Windows; XDG state Linux). Packaged builds never use `tools/.dumps`.
- [ ] Add rolling file log sink (size cap + count/age cap) and startup retention prune (TTL + count). Never delete active current-PID file being written; ignore clock-skew negative ages safely.
- [ ] Apply same logical path normalization in manifest (`%LOCALAPPDATA%` / `<USER_HOME>` / `$XDG_STATE_HOME`).
- [ ] Update `dev.ps1 dump-capture` to read configured dump dir (and keep explicit `-DumpDir` override).

### C. Formal crash/hang modes

- [ ] Formalize CLI/config modes:
  - `--watchdog-timeout <seconds>` (0/absent disables): monitors startup and close phases (same value); on timeout emit diagnostics + managed dump text; exit code `10`.
  - `--crash-dump` enables crash-dump handling per `crashDumpMode`; `--dump-dir <path>` overrides dump dir.
  - `crashDumpMode`: `off|managed|native|managed+native` (`managed`=ClrMD txt on fatal path; `native`=platform-native capture/config/readiness; `managed+native`=both).
  - Crash/dump-triggered fatal path exit code `11` (document; keep script compatibility where needed). Existing `--test-crash` keeps working.
- [ ] Keep `DumpAndExitService` named IPC (`Global\CsSshClient_DumpAndExit` / SIGUSR1 where supported) as manual dump-and-exit trigger; document contract and platform behavior.
- [ ] Ensure single-flight dump (`Interlocked.CompareExchange`) across watchdog/IPC/crash/test-crash paths.
- [ ] Dump handler safety: no allocations-heavy work on crashing thread beyond bounded write; never throw; stage-aware reason (`signal|watchdog|crash|test-crash|ui|bg|task`).
- [ ] Linux/macOS: SIGUSR1 handler only flags+wakes consumer; no file I/O in signal context.
- [ ] Docs: modes, exit codes, config keys, platform tool install/config instructions (WER/procdump/createdump/dotnet-dump as applicable), native-dump privacy warning.

### D. SSH.NET observability (safe/public API only)

- [ ] Audit current `SshNetLoggerAdapter`/`SshDiagnostics`/session events for additional safe public-API signals (connect/disconnect reason, auth method attempted names, keepalive config values, timeout settings, host key algorithm/fingerprint metadata already available, forwarding lifecycle).
- [ ] Add only fields available without SSH.NET fork/private reflection into SSH payloads.
- [ ] Explicitly record unavailable fields in snapshot/manifest capability notes (packet/channel IDs, rekey reason, server accepted-method list, keepalive probe success/missed, DNS detail) - no fake data.
- [ ] Reconfirm redaction covers any newly logged values.

### E. Cross-platform support (code paths; Linux may be untested)

- [ ] Path/config resolution works on Windows + Linux; macOS paths compile-safe where touched.
- [ ] Linux dump recipe/support: createdump env vars (`DOTNET_DbgEnableMiniDump`, `DOTNET_DbgMiniDumpName`, `DOTNET_DbgMiniDumpType`) surfaced in diagnostics/readiness; SIGUSR1 supported.
- [ ] File permissions on Unix for logs/dumps dirs/files (`0700`/`0600`) where supported by BCL APIs.
- [ ] Do not require Linux runtime validation before merge unless available; document "supported by code, Windows verified, Linux manual smoke optional".

### F. Avalonia swallowed exceptions / Release trace bridge

- [ ] Bridge `Trace`/Avalonia logging to `DebugLog` in Release-safe way (no secret leakage, bounded).
- [ ] Capture unhandled UI/background/task exceptions through existing `CrashDiagnostics` path with stable reason/stage labels.
- [ ] Ensure dispatcher/UI-thread hang diagnostics include stage + managed stacks (existing ClrMD path) and are visible in exported bundle.

## Test plan (required before done)

- [ ] Core tests: exporter manifest/hashes/redaction/anonymization, missing-file tolerance, native-dump opt-in gate, retention prune (FakeTimeProvider), config load/precedence/defaulting rules, path normalization.
- [ ] Core/Desktop tests: `DebugLog` ring + rolling sink behavior under concurrent writes; export re-sanitizes canary secret/control chars.
- [ ] Ssh tests: no new secret leakage in diagnostics; safe public-API fields only.
- [ ] Desktop/child-process tests where feasible: watchdog timeout triggers dump+exit code; `--test-crash`/dump-and-exit single-flight; bundle export command produces readable zip.
- [ ] Existing suites pass: `CsSshClient.Core.Tests`, `CsSshClient.Ssh.Tests`, `CsSshClient.Desktop.Tests`.

## Risks / notes

- `DumpAndExitService.DefaultDumpDirectory()` currently prefers repo-root `tools/.dumps` when `CsSshClient.slnx` is found; must be unified with resolved path precedence/config (dev repo context only; packaged never uses `tools/.dumps`).
- `tools-config.json` currently contains only `{"version":1,"tools":{}}`; schema extension affects app + `dev.ps1`. Dev uses `tools/tools-config*.json`; production uses `%LOCALAPPDATA%\CsSshClient\tools-config.json` (same schema).
- Native dumps may contain secrets from process memory; default remains opt-out; `managed+native` must be explicit.
- Linux is code-supported but may be untested in this environment (accepted for 0.2.6).
- SSH.NET 2026.0.1 limits remain for packet/channel/rekey/keepalive-probe internals (per q1-q5); do not fake.

## Out of scope

- SSH.NET fork/private patch.
- New SSH protocol features (SFTP browser, vault, tunnels UI beyond existing, etc.).
- Always-on telemetry / OTLP upload.
- Guaranteed Linux/macOS manual validation in CI for this version.