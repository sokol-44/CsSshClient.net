# 0.2.6 TODO - Diagnostics, crash dumps & observability

Source: `../../../../docs/work-items/20261213-1204-diagnostics-crashdump-observability/`.
Plan: `plan.md`. Questions/blockers: `questions.md`.

## Decisions / blockers (resolved)

- [x] Q1 path precedence resolved: config override > dev/repo `tools/.dumps` (repo-root/dev context) > OS user-state dir; same for logs+dumps; packaged never uses `tools/.dumps`.
- [x] Q2 config ownership/schema resolved: dev `tools/tools-config*.json`; production `%LOCALAPPDATA%\CsSshClient\tools-config.json`; same schema; precedence CLI > env > local > context > defaults; `crashDumpMode=off|managed|native|managed+native`.
- [x] Q3 mode contract resolved: `--watchdog-timeout <sec>` startup+close, `--crash-dump`, `--dump-dir`; exit codes 10 watchdog / 11 crash-dump fatal; IPC Global\CsSshClient_DumpAndExit + SIGUSR1.

## A. Diagnostic bundle export

- [x] Extend `DiagnosticBundleService` to export zip with `manifest.json`, `snapshot.json`, `ring-buffer-tail.log`, `logs/*`, `dumps/dump-*.txt`.
- [x] Add native dump opt-in (`IncludeNativeDumps`, default false) for `.dmp`/`coredump.*` with explicit UI warning.
- [x] Re-sanitize all text entries on export; anonymize host/user identifiers in manifest/snapshot by default.
- [x] Add SHA-256/size/timestamp per entry; logical path normalization (no raw user profile paths).
- [x] Desktop UI: "Export Diagnostic Bundle..." + "Open diagnostics folder" + status; export off UI thread.
- [x] Tolerate missing/locked files (record in manifest) without failing whole export.

## B. Retention / rotation / config

- [x] Add `diagnostics` config block to `tools-config*.json` schema (paths/limits/age caps/mode defaults, `crashDumpMode`); no hardcoded values.
- [x] Implement config loader + precedence (CLI > env > local > context config > defaults) and path rule (config > dev repo `tools/.dumps` > OS user-state dir; packaged never `tools/.dumps`).
- [x] Add rolling file log sink (size/count/age cap) + startup prune.
- [x] Make `DumpAndExitService.DefaultDumpDirectory()` and `dev.ps1 dump-capture` use resolved config/path rule.
- [x] Add tests for retention/rotation/clock-skew safety (temp-dir deterministic prune tests).

## C. Crash/hang formal modes

- [x] Add `--watchdog-timeout <seconds>` mode (dump + bounded exit; exit code 10) with stage-aware reason.
- [x] Add `--crash-dump` + `--dump-dir <path>` + `crashDumpMode=off|managed|native|managed+native` (managed txt; native WER/procdump/createdump guidance/readiness; combined); exit code 11 for crash/dump fatal path.
- [x] Keep/verify `CsSshClient_DumpAndExit` IPC and SIGUSR1 path; single-flight across all triggers (existing service kept; configured dump dir honored).
- [x] Document modes/exit codes/tool install-config in usage docs (and dump-capture config behavior).

## D. SSH.NET safe/public observability

- [x] Audit/add safe public-API diagnostics fields (readiness/snapshot/manifest safe subset; no fork/private payload access).
- [x] Record SSH.NET-limited unavailable fields as explicit capability notes (no fake values).
- [x] Redaction/sanitization tests for exported values.

## E. Cross-platform (Windows must-do, Linux supported/possibly untested)

- [x] Windows path/config/mode behavior verified (build + tests + harness).
- [x] Linux/XDG path + SIGUSR1 + createdump env/readiness code paths implemented (smoke optional; Linux untested by decision).
- [x] Unix log/dump file permissions (`0600`) / dirs (`0700`) where supported (best effort; no-op on Windows).

## F. Avalonia/Release exception capture

- [x] Bridge Avalonia/Trace logs to `DebugLog` in Release (bounded, sanitized).
- [x] Ensure unhandled UI/bg/task exceptions flow through CrashDiagnostics with dump+reason+stage (existing handlers kept; exit code 11 on fatal).
- [x] Confirm exported bundle contains relevant crash/hang context (snapshot/tail/logs/dumps/manifest).

## Tests / verification (required before done)

- [x] Core tests: bundle export, redaction/anonymization, hashes/manifest, native-dump opt-in, retention, config precedence, readiness.
- [x] Ssh tests: existing suite passing (no new SSH.NET-fork behavior added).
- [x] Desktop/child-process tests: watchdog timeout + dump-and-exit harness + existing desktop crash diagnostics tests.
- [x] `dotnet build CsSshClient.slnx -c Debug` clean.
- [x] `dotnet test` targeted suites passing: Core 191, Ssh 152, Desktop 135.
- [x] Automated smoke: harness watchdog/crash produced dump artifacts + exit codes; bundle export covered by tests (GUI manual smoke optional).

## Docs / release hygiene

- [x] Update `docs/usage.md` (diagnostics export/modes/privacy/config); dump-capture config behavior updated.
- [x] Update changelog + Directory.Build.props version to 0.2.6.
- [x] Keep `just` commands working/updated (dump-capture honors configured dump dir).