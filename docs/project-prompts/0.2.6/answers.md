# 0.2.6 Answers - Diagnostics, crash dumps & observability

Resolved decisions (accepted 2026-12-13; user accepted suggestions with correction: `crashDumpMode` includes `managed+native`).

## Q1. Path precedence rule (B) - RESOLVED

Precedence for **app runtime** logs/dumps:
1. (a) Config value if set (`diagnostics.logDirectory` / `diagnostics.dumpDirectory`).
2. (b) Dev/repo context: `tools/.dumps` when repo root is detected (`CsSshClient.slnx`) **and** `tools/.dumps` exists (or is selected by dev tooling). Dev runs may use `tools/.dumps`.
3. (c) OS user state dir fallback:
   - Windows: `%LOCALAPPDATA%\CsSshClient\logs` and `%LOCALAPPDATA%\CsSshClient\dumps`
   - Linux: `$XDG_STATE_HOME/CsSshClient/logs|dumps` or `~/.local/state/CsSshClient/logs|dumps`
   - macOS (code-path support): `~/Library/Logs/CsSshClient` / `~/Library/Application Support/CsSshClient/dumps` (or XDG override if used)

Rules:
- Same rule applies to log files and dump files (separate log/dump subdirs).
- Packaged/end-user builds never write to `tools/.dumps` (no repo-root marker => falls to (c) unless config overrides).
- Default/fallback is OS user-state path (Windows default: `%LOCALAPPDATA%\CsSshClient\...`), not `tools/.dumps`.
- `tools-config*.json` provides config values; no hardcoded path literals in code except the OS-state fallback rule.

## Q2. `tools-config*.json` schema / ownership - RESOLVED

Ownership:
- Dev/repo: app/tools read `tools/tools-config.json` + `tools/tools-config.local.json` (existing dev tooling config location).
- Production/packaged Desktop: reads `%LOCALAPPDATA%\CsSshClient\tools-config.json` (same schema) as user/app config location.
- Same JSON schema in both contexts.

Precedence: CLI args > env vars > `tools/tools-config.local.json` (dev/local override) > `tools/tools-config.json` or `%LOCALAPPDATA%\CsSshClient\tools-config.json` (context config) > built-in safe defaults.

Accepted schema:

```json
{
  "version": 1,
  "tools": { },
  "diagnostics": {
    "logDirectory": "",
    "dumpDirectory": "",
    "logMaxFileBytes": 2097152,
    "logMaxFiles": 10,
    "logMaxTotalBytes": 10485760,
    "logRetentionDays": 7,
    "dumpTextMaxFiles": 10,
    "dumpTextRetentionDays": 7,
    "nativeDumpMaxFiles": 2,
    "nativeDumpRetentionDays": 3,
    "ringBufferLines": 1000,
    "exportDefaultIncludeNativeDumps": false,
    "watchdogTimeoutSeconds": 0,
    "crashDumpMode": "off"
  }
}
```

Notes:
- `crashDumpMode` values: `off|managed|native|managed+native` (correction accepted).
- Built-in safe defaults exist for bootstrap, but runtime-resolved values come from config/default-resolution (no scattered hardcoded values).

## Q3. Formal mode names / contract - RESOLVED

CLI/config:
- `--watchdog-timeout <sec>` (0/absent disables). Same configured value applies to monitored startup and close phases.
- `--crash-dump` enables crash-dump handling per configured mode.
- `--dump-dir <path>` overrides dump directory for the run.
- `crashDumpMode`: `off|managed|native|managed+native`.
  - `managed`: write managed ClrMD txt dump on fatal path (current capability).
  - `native`: enable/configure platform-native capture where supported (WER/procdump/createdump guidance/config hooks as applicable) and record readiness.
  - `managed+native`: both.

Watchdog scope: monitors startup and close phases (stage-aware). Timeout triggers dump + bounded exit.

Exit codes (add to docs): `10` = watchdog timeout; `11` = crash/dump-triggered fatal path (test-crash/crash handler). (If an existing code is already required by scripts, keep compatibility and document.)

IPC: keep Windows named event `Global\CsSshClient_DumpAndExit` + Unix SIGUSR1 (already in code). Linux tests skipped for now; code/doc supported.

Docs required: modes, exit codes, config keys, platform tool install/config instructions (WER/procdump/createdump/dotnet-dump as applicable), and privacy warnings for native dumps.

## Q4. Diagnostic bundle scope/details - RESOLVED

- Bundle file name/location: save picker suggests name; default dir = dumps dir.
- Include SSH session metadata (host alias, anonymized host/user, port, auth method names, fingerprint) anonymized by default.
- Include config snapshot with secrets stripped and paths normalized.
- Include effective diagnostics config values (safe subset) in manifest.
- Minimum supported export format version = 1.

## Q5. Linux "supported but may be untested" - RESOLVED

- Code-path support + unit tests + Windows verification = done for 0.2.6.
- No Linux CI/manual smoke required before tagging 0.2.6.
- Mandatory now (implemented, not tested): XDG paths, SIGUSR1, `0600/0700`, createdump env readiness text only.