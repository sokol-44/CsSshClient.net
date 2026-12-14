# 0.2.6 Questions - Diagnostics, crash dumps & observability

Status: **RESOLVED** (see `answers.md`, accepted 2026-12-13).

## Q1. Path precedence rule (B) - RESOLVED
- Config override > dev/repo `tools/.dumps` (when repo root detected / dev context) > OS user-state dir (`%LOCALAPPDATA%\CsSshClient\logs|dumps` on Windows, XDG on Linux).
- Same rule for logs and dumps. Packaged/end-user builds never write to `tools/.dumps`.
- No hardcoded path literals except OS-state fallback rule.

## Q2. `tools-config*.json` schema / ownership - RESOLVED
- Dev/repo: `tools/tools-config.json` + `tools/tools-config.local.json`.
- Production: `%LOCALAPPDATA%\CsSshClient\tools-config.json` (same schema).
- Precedence: CLI args > env vars > tools-config.local.json > context config > built-in safe defaults.
- `crashDumpMode`: `off|managed|native|managed+native`.

## Q3. Formal mode names / contract - RESOLVED
- `--watchdog-timeout <sec>` (0/absent disables), `--crash-dump`, `--dump-dir <path>`.
- Watchdog monitors startup and close phases (same timeout value). Exit codes: watchdog timeout `10`, crash/dump-triggered fatal path `11` (document; keep compatibility if scripts require).
- IPC: `Global\CsSshClient_DumpAndExit` + Unix SIGUSR1. Linux tests skipped for now.
- `crashDumpMode` manages managed/native/combined behavior; docs must include tool install/config instructions.

## Q4. Diagnostic bundle scope/details - RESOLVED
- Save picker default dir = dumps dir; session metadata anonymized by default; config snapshot stripped/normalized; effective safe diagnostics config in manifest; format version = 1.

## Q5. Linux "supported but may be untested" - RESOLVED
- Code-path support + unit tests + Windows verification = done for 0.2.6.
- No Linux CI/manual smoke required before tag.
- Mandatory now (implemented, not tested): XDG paths, SIGUSR1, `0600/0700`, createdump env readiness text only.