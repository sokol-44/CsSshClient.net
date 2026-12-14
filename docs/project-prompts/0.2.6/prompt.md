# 0.2.6 Prompt - Diagnostics, crash dumps & observability

Use `docs/work-items/20261213-1204-diagnostics-crashdump-observability/` as the source work item.

Implement CsSshClient.net 0.2.6 by extending existing diagnostics/crash-dump code (do not redesign from scratch). Must-do now: Windows. Linux must be supported by code/config paths but may be untested.

Deliver:
- A: Diagnostic bundle export (manifest + secret-free snapshot + sanitized DebugLog ring tail + rotated logs + ClrMD `dump-*.txt`) wired to Desktop UI.
- B: Log/dump retention + rotation with startup prune. Path rule (resolved): config override > dev/repo `tools/.dumps` (repo-root/dev context) > OS user-state dir (`%LOCALAPPDATA%\CsSshClient\logs|dumps` Windows / XDG state Linux). Same for logs+dumps; packaged never uses `tools/.dumps`. All paths/limits from `tools-config*.json` (no hardcoded values).
- C: Formal crash/hang modes: `--watchdog-timeout <sec>` (startup+close, exit 10), `--crash-dump`, `--dump-dir`, `crashDumpMode=off|managed|native|managed+native` (exit 11 fatal crash/dump path), and existing `CsSshClient_DumpAndExit` IPC + SIGUSR1, with documented testable contract.
- D: Only safe/public-API SSH.NET observability improvements; no fork. Mark SSH.NET-limited gaps deferred.
- E: Cross-platform code paths/recipes/config model (Linux/macOS) supported.
- F: Avalonia swallowed exceptions / `Trace` -> `DebugLog` bridge in Release.

Config ownership (resolved): dev reads `tools/tools-config.json` + `tools/tools-config.local.json`; production reads `%LOCALAPPDATA%\CsSshClient\tools-config.json` (same schema). Precedence: CLI args > env vars > local > context config > built-in safe defaults.

Guardrails:
- Privacy by construction + re-sanitize on export. No passwords/passphrases/private keys/agent material/SSH channel payloads/terminal buffer contents. Anonymize host/user identifiers in exports. Native memory dumps (`.dmp`/core) opt-in only with explicit warning.
- Build on `DebugLog`, `SessionDiagnosticsRegistry`, `CrashReport`/`CrashDiagnostics`, `DumpAndExitService`, `DumpDiagnostics`, `DiagnosticBundleService`, `dev.ps1 dump-capture`.
- Keep `just` / `tools/dev.ps1` as the base command surface.
- Core BCL-only where possible; prod supports all platforms.

Verification required before done: Debug build clean + Core/Ssh/Desktop tests passing; include child-process/watchdog/dump-artifact tests where feasible. Manual smoke optional.

Open questions to resolve before/while implementing: `docs/project-prompts/0.2.6/questions.md`.