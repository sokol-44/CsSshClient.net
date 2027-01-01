# Developer commands (0.2.36)

`tools/dev.ps1` is the single source of truth for developer workflows. Humans may
use the optional `just` wrapper (`just --list`) instead of calling PowerShell
directly. Command bodies live in `tools/dev-lib/<command>.ps1`; shared helpers,
docs-derived help and validation live in `tools/dev-lib/_common.ps1`. Standalone
tool scripts (fuzz engine, profiler, analyzers, publish, audit) also live in
`tools/dev-lib/`; data/config stay in `tools/`. Help text is extracted from this
file by heading and rendered with PowerShell `Show-Markdown` on an interactive
terminal (plain text when redirected or with `-NoRender`). Linux setup:
[`dev-linux.md`](dev-linux.md), generated in part by `dev.ps1 linux-parity`.

## Command line

Commands: `agent-env analyze audit bench build check check-security check-skipped-tests clean conformance dump-capture format fuzz fuzz-repro glyph-audit install-hooks lint linux-parity profile quality-report rig test`.
Help for one command: `pwsh -NoProfile -File tools/dev.ps1 <command> help`.
Full documentation: `docs/development/dev-commands.md`.
Read-only catalogs: `pwsh -NoProfile -File tools/dev.ps1 -List`.

### dev.ps1 (direct)

```powershell
# General help; -Help is equivalent; no command also prints general help.
pwsh -NoProfile -File tools/dev.ps1
pwsh -NoProfile -File tools/dev.ps1 -Help
# Per-command help; 'help' as first/second argument is never passed to a command body.
pwsh -NoProfile -File tools/dev.ps1 <command> help
pwsh -NoProfile -File tools/dev.ps1 help <command>
# Run a command: positional target first (only clean), then named switches.
pwsh -NoProfile -File tools/dev.ps1 <command> [<positional>] [switches]
# List all available enumerations without running any command.
pwsh -NoProfile -File tools/dev.ps1 -List
```

Invalid commands, disallowed/conflicting switches and bad values print
`ERROR <reason>` + a help hint on stderr and exit 2; no PowerShell exception or
stack trace is shown. Allowed values and conflicts are in the Switches table.

### via just

```powershell
just --list                       # all recipes with descriptions
just                              # general help (same as no-arg dev.ps1)
just help                         # general help
just help <command>               # per-command help
just command-help <command>       # per-command help (same output as above)
just <command> help               # per-command help (same output as above)
just <command> [args]             # run a recipe; switches are passed to dev.ps1 as-is
just dev <command> [args]         # raw passthrough for any dev.ps1 invocation
```

All three per-command help forms (`just help <cmd>`, `just command-help <cmd>`,
`just <cmd> help`) print identical text. Recipe parameters cover the common
cases only; the full switch set, defaults and conflicts are in this document.

| Command | Purpose | Switches | Conflicts / constraints |
|---|---|---|---|
| `agent-env` | Read-only cross-platform environment gatherer | `-Format`, `-SaveTo`/`-OutputPath`, `-List` | `-List` with output switches; never installs or builds |
| `analyze` | Roslynator Triage/Gate after a Debug build | `-AnalyzeMode`, `-Projects`, `-List` | `-List` with `-AnalyzeMode`/`-Projects` |
| `audit` | Dependency vulnerability audit + consolidated agent report | `-ReportDir`, `-SaveTo`/`-OutputPath`, `-List` | `-List` with audit switches; High/Critical = exit 2 |
| `bench` | BenchmarkDotNet campaign + agent report | `-Filter`, `-Project` | none |
| `build` | Self-contained publish under `release/` + apphost `-V` check | `-Config`, `-Rid`, `-List` | `-List` with `-Config`/`-Rid` |
| `check` | Local quality gate meta-command (lint/build/format/analyze/quality-report/test/check-skipped-tests) | `-Config`, `-Severity` | reports first failing step; optional tools/TRX => SKIP |
| `check-security` | Security gate: NuGet audit + optional gitleaks/OSV (skip when absent) | none | optional tools missing => SKIP, not failure |
| `check-skipped-tests` | Audit TRX skips against `tools/skip-allowlist.json` | `-TrxPath`, `-AllowlistPath` | `-TrxPath` required; untracked/expired/invalid skip = exit 1 |
| `clean` | Dry-run/apply removal of dated run artifacts | `<target>`, `-OlderThanDays`, `-List`, `-Apply`, `-DeleteRun` | `-List`↔`-Apply`/`-DeleteRun`; `-DeleteRun`↔`-OlderThanDays`; `-Apply` needs a target |
| `conformance` | xterm escape-sequence coverage report (ANSI stripped) | `-Config`, `-Filter`, `-Strict`, `-SaveTo`/`-OutputPath`, `-List` | `-List` with run switches; `-Strict` fails below 100% |
| `dump-capture` | Native crash dump helper (procdump / WER LocalDumps) | `-DumpDir`, `-DumpCount`, `-Seconds`, `-AppPath`, `-AppArgs`, `-DryRun`, `-ApplyWer`, `-RemoveWer` | `-ApplyWer`↔`-RemoveWer`; `-DryRun`↔`-ApplyWer`/`-RemoveWer`; Windows-only |
| `format` | `dotnet format --verify-no-changes` gate (check only) | `-Severity` | none |
| `fuzz` | SharpFuzz/libFuzzer campaign + agent findings report | `-Target`, `-Seconds`, `-MaxLen`, `-List` | `-List` with `-Seconds`/`-MaxLen` |
| `fuzz-repro` | Replay one finding or all five committed seeds | `-Target`, `-InputFile`, `-All`, `-List` | `-All`↔`-Target`/`-InputFile`; `-List` read-only |
| `glyph-audit` | Run Desktop glyph harness smoke tests; write TRX/log artifacts | `-Config`, `-Filter`, `-List` | `-List` read-only |
| `install-hooks` | Point `core.hooksPath` at `tools/hooks` | none | none |
| `lint` | PSScriptAnalyzer gate with justified suppressions | `-Path`, `-Severity`, `-Settings`, `-List`, `-SaveTo`/`-OutputPath` | `-List` with scan/report switches; findings = exit 2 |
| `linux-parity` | Windows host state + Debian/Fedora dev-env checklist | `-OutputPath` | none |
| `profile` | dotnet-trace/counters/gcdump/dump capture + agent report | `-Mode`, `-ProcessId`, `-ProcessName`, `-Seconds`, `-List` | `-List` with capture switches |
| `quality-report` | Report-only lizard/jscpd hotspot and duplication scan | `-Path`, `-CcnThreshold`, `-LengthThreshold` | optional tools absent => SKIP, never fails |
| `rig` | Manual-only live LAN RigProbe (50 scenarios) | `-Scenario`, `-Config`, `-DebugLevel`, `-IdentityFile`, `-IdentityAgent`, `-IdentitiesOnly`, `-List` | `-List` read-only; `-IdentitiesOnly` requires `-IdentityFile`; never a gate |
| `test` | Full suite, logical group, name filter or results display | `-All`, `-Group`, `-Test`, `-ListGroups`, `-SaveTo`/`-OutputPath`, `-NoRender` | `-ListGroups`↔run selectors; `-All`↔`-Group`/`-Test`; `-Group`↔`-Test` |

## Switches

Values apply only to the commands listed. Defaults match `tools/dev.ps1 param(...)`.
A conflict means the combination is rejected before any work starts, with the
reason printed as `ERROR ...` (exit 2).

| Switch | Default | Allowed / form | Commands | Description | Conflicts / constraints |
|---|---|---|---|---|---|
| `-Config` | `Debug` | `Debug\|Release\|Both` | build, check | Publish configuration (`Both` writes `release/debug` and `release/prod`); `check` forwards it to `build`. | `build -List` |
| `-Rid` | `win-x64` | RID string | build | Self-contained runtime identifier. | `build -List` |
| `-Target` | `terminal` | `terminal\|cli\|json\|agent\|sshconfig\|all` | fuzz | Fuzz target registry entry; `all` = every enabled target. | unknown/disabled target errors; `-List` still filters |
| `-Seconds` | `60` | int | fuzz, profile | Campaign duration / capture duration. | `fuzz -List`, `profile -List` |
| `-MaxLen` | `65536` | int | fuzz | Maximum input length fed to libFuzzer. | `fuzz -List` |
| `-InputFile` | empty | repo-relative or absolute path | fuzz-repro | Single fuzz input to replay (finding or seed). | `fuzz-repro -All`, `fuzz-repro -List` |
| `-Mode` | `all` | `trace\|counters\|gcdump\|dump\|all` | profile | Capture set. | `profile -List` |
| `-ProcessId` | `0` | int (0 = resolve by name) | profile | Target process id. | `profile -List` |
| `-ProcessName` | `CsSshClient` | string | profile | Process name used when `-ProcessId 0`. | `profile -List` |
| `-Filter` | `*` | BDN filter string / fixture substring | bench, conformance | Benchmark filter; for conformance, filters printed lines only (runner has no args). | `conformance -List` |
| `-Strict` | off | switch | conformance | Fail when coverage != 100% or any error/crash line appears. | `conformance -List`; current 76/76 passes, historical 16/76 failed |
| `-Scenario` | empty (all) | case-insensitive substring | rig | Filter the 39 RigProbe scenarios; no value = all. | `rig -List` |
| `-DebugLevel` | `0` | `0\|1\|2\|3` | rig | Child-only `RIG_DEBUG`; 0 = unset. | `rig -List` |
| `-IdentityFile` | empty (default `%TEMP%\rig-keys`) | repeatable path | rig | Key list mapped to RigProbe `--key`; OpenSSH + `.ppk` v2/v3. | `rig -List`; explicit missing path = exit 2 |
| `-IdentityAgent` | empty (`none`) | `none\|system\|<path>` | rig | Agent mode mapped to `--agent`; `system` = default resolution. | `rig -List`; agent scenarios keep their own `SSH_AUTH_SOCK` |
| `-IdentitiesOnly` | off | switch | rig | Sets `IdentitiesOnly=true` (0.1.9). | `rig -List`; requires `-IdentityFile` |
| `-Project` | `tools/Benchmarks/CsSshClient.Benchmarks.csproj` | repo-relative path | bench | Benchmark harness project. | none |
| `-AnalyzeMode` | `Gate` | `Gate\|Triage` | analyze | Gate = warning/error only; Triage = hidden severity (diagnostics found). | `analyze -List` |
| `-Projects` | `CsSshClient.Core,CsSshClient.Ssh,CsSshClient.Desktop` | comma-separated | analyze | Roslynator `--projects` scope. | `analyze -List` |
| `-Severity` | `warn` | `info\|warn\|error` (format); `Error\|Warning\|Information\|All` (lint) | format, lint, check | `dotnet format --severity`; PSScriptAnalyzer severities (default = Error+Warning); `check` forwards it to `format`. | `format -List` n/a; `lint -List` |
| `-Path` | empty (`tools` / `src`) | repo-relative dir or file | lint, quality-report | PSScriptAnalyzer scan scope (`tools`); lizard/jscpd scan path (`src`). | `lint -List` |
| `-Settings` | empty (`tools/psscriptanalyzer-settings.psd1`) | path to `.psd1` | lint | Rule settings with documented suppressions. | `lint -List` |
| `-Format` | `keyvalue` | `keyvalue\|json` | agent-env | Output shape; both emit identical keys. | `agent-env -List` |
| `-ReportDir` | empty (dated run dir) | absolute or repo-relative path | audit | Directory for `audit-yyyy-MM-dd.md`; always passed explicitly to the child script. | `audit -List` |
| `<target>` (position 1) | empty | `fuzz\|profile\|bench\|analyze\|all` | clean | Which dated run dirs to consider. | required unless `-List`; empty + `-List` = all |
| `-OlderThanDays` | `7` | int | clean | Age cutoff in days; also honored by `-List`. | `clean -DeleteRun` |
| `-List` | off | switch | fuzz, fuzz-repro, profile, analyze, build, lint, audit, conformance, rig, agent-env, clean | Read-only catalog (targets / rules / scenarios / sections / dated runs). | action switches of the same command (`-Apply`, `-Seconds`, `-Path`, …) |
| `-Apply` | off | switch | clean | Actually delete (default is dry-run). | `clean -List`; requires a target |
| `-DeleteRun` | empty | stamp prefix | clean | Delete one run by prefix instead of by age. | `clean -List`, `-OlderThanDays` |
| `-All` | off | switch | test, fuzz-repro | Full test suite; for fuzz-repro, replay five committed seeds. | `test` selectors; `fuzz-repro -Target`/`-InputFile` |
| `-Group` | empty | group names from `tools/test-groups.json` | test | Logical test groups; repeatable. | `-All`, `-Test`, `-ListGroups` |
| `-Test` | empty | `FullyQualifiedName` substring | test | Single-test filter. | `-All`, `-Group`, `-ListGroups` |
| `-ListGroups` | off | switch | test | List groups from `tools/test-groups.json` (no build). | `-All`, `-Group`, `-Test` |
| `-SaveTo` | empty | absolute or repo-relative path | test, lint, audit, conformance, rig, agent-env | Save consolidated report; `-SaveTo .` uses the dated run dir. | command `-List` |
| `-OutputPath` | empty | absolute or repo-relative path | linux-parity, test, lint, audit, conformance, rig, agent-env | Alias of `-SaveTo` for report paths. | command `-List` |
| `-CcnThreshold` | `15` | int | quality-report | lizard cyclomatic-complexity warning threshold. | none |
| `-LengthThreshold` | `80` | int | quality-report | lizard NLOC warning threshold. | none |
| `-TrxPath` | empty | one or more `.trx` paths | check-skipped-tests | TRX result files to audit (required). | none |
| `-AllowlistPath` | `tools/skip-allowlist.json` | path to JSON allowlist | check-skipped-tests | Allowlist with `namePattern`/`name`, `reason`, `workItem`, `expires`. | none |
| `-ResultsDir` | empty | absolute or repo-relative path | test | Directory for TRX logger output (`test -All`); `check` supplies its run dir. | none |
| `-Help` | off | switch | all | Show help (equivalent to no args / `<cmd> help`). | none |
| `-NoRender` | off | switch | all | Force plain text instead of `Show-Markdown` on a TTY. | none |

## Rough timings

Rules of thumb measured on this Windows host (SDK 10.0.404, i7-4600M); not
gates — machine/IO/cache dependent. `-Seconds` dominates fuzz/profile.

| Command | Typical invocation | Rough wall-clock | Why |
|---|---|---|---|
| `build` | `-Config Debug` | ~45-60 s | Self-contained publish + apphost `-V`; `Both` roughly doubles. |
| `fuzz` | `-Target terminal -Seconds 60` | ~1.5-2 min | Publish + allowlist instrumentation before the 60 s libFuzzer budget; `-Seconds 1200` ~20-22 min, a crash ends early. |
| `profile` | `-Mode all -Seconds 20` | ~30-90 s | Capture budget + tool startup + PerfView/SpeedScope conversion; `dump` pauses the target. |
| `bench` | `-Filter '*'` | ~3-4 min | 13 BenchmarkDotNet cases (204 s baseline at 0.1.20); filtered cases ~10-60 s. |
| `analyze` | `-AnalyzeMode Gate` | ~1-2 min | Debug build (~50 s) + Roslynator CLI pass. |
| `format` | default | ~5-20 s | `dotnet format --verify-no-changes` on first-party paths only. |
| `lint` | default | ~3-8 s | PSScriptAnalyzer over tools with settings file. |
| `fuzz-repro` | `-All` | ~1-3 min | Five uninstrumented driver builds + one replay each. |
| `audit` | default | ~10-30 s | `dotnet list package --vulnerable` (NuGet restore may dominate). |
| `conformance` | default | ~5-15 s | 76 fixture replays, ANSI stripped. |
| `rig` | `-Scenario agent` | ~5-60 s | Live sshd round trips; all 39 takes several minutes. |
| `agent-env` | default | ~1-2 s | Read-only probes (`git`, `Get-Command`, JSON manifests). |
| `clean` | `-OlderThanDays 7` | < 1 s | Directory scan; `-Apply` time scales with deleted files. |
| `test` | `-Group core` | ~1 min | Build (~50 s) + group; `-All` ~2-3 min (Ssh timeout flake adds ~10 s). |
| `install-hooks` | default | < 1 s | One `git config` write. |
| `linux-parity` | default | ~1-3 s | Host probes (`dotnet --list-*`, `git`, csproj XML scan). |
| `quality-report` | default | ~1-5 s | lizard/jscpd over `src` (SKIP when absent). |
| `check-skipped-tests` | `-TrxPath <trx>` | < 1 s | TRX XML + allowlist check. |
| `check` | default | ~3-5 min | All gate steps including quality-report and skip audit. |

## Examples

### agent-env

agent-env — read-only, cross-platform environment gatherer (no builds, no
installs, no network, no git writes).
Switches: `-Format keyvalue|json` (default keyvalue; identical key names in both),
`-SaveTo`/`-OutputPath` (optional report), `-List` (sections + redaction policy).
Sections: `repo`, `paths`, `toolchain`, `env`, `config`, `baseline`, `versions`,
`notes`. Missing exes are `absent`; unverifiable values are `unknown`. Proxy and
`SSH_AUTH_SOCK` values are never emitted (names + `set|unset` only).
Time: ~1-2 s. End: one `key=value` per line or one JSON object.

```powershell
# Slim agent-parseable snapshot of this host.
pwsh -NoProfile -File tools/dev.ps1 agent-env
# Same keys as one JSON object.
pwsh -NoProfile -File tools/dev.ps1 agent-env -Format json
# Read-only catalog of sections and redaction policy.
pwsh -NoProfile -File tools/dev.ps1 agent-env -List
just agent-env
```

Verified on Windows (pwsh 7.6.10) and on the rig via `pwshdotnet@192.168.0.12`
(pwsh 7.7.0): identical 103 keys; platform-specific tools reported `absent`.

### analyze

analyze — Roslynator `Gate|Triage` after `dotnet build CsSshClient.slnx -c Debug`.
Switches: `-AnalyzeMode Gate|Triage` (default Gate), `-Projects 'A,B,C'`,
`-List` (list modes). `-List` conflicts with `-AnalyzeMode`/`-Projects`.
Time: ~1-2 min (Debug build ~50 s + Roslynator pass).
Report: tools/.analysis/runs/<stamp>-<mode>/analyze-for-agent.md; Gate counts warning/error lines only.

```powershell
# Gate pass: only warning/error diagnostics are fatal; -Projects scopes the run.
pwsh -NoProfile -File tools/dev.ps1 analyze -AnalyzeMode Gate
# Triage pass: all severities, restricted to two projects.
pwsh -NoProfile -File tools/dev.ps1 analyze -AnalyzeMode Triage -Projects 'CsSshClient.Core,CsSshClient.Ssh'
# Enumeration only: Gate|Triage with their exit-code semantics.
pwsh -NoProfile -File tools/dev.ps1 analyze -List
just analyze -AnalyzeMode Triage
just analyze-list
```

`--projects` takes multiple values after ONE flag (repeating the flag errors).
CLI exit 1 includes hidden/suppressed diagnostics in excluded scopes, so Gate
filters file-log lines to `warning|error` severity; Triage expects exit 1.

### audit

audit — `dotnet list package --vulnerable --include-transitive` wrapper.
Switches: `-ReportDir <path>` (default `tools/.analysis/runs/<stamp>-audit/`),
`-SaveTo`/`-OutputPath` (consolidated `audit-for-agent.md`), `-List` (command,
default report dir, exit semantics; read-only).
Time: ~10-30 s (NuGet restore may dominate). End: `AUDIT verdict=... exit=...`
plus the report containing raw output and verdict; High/Critical -> exit 2 but
the report is still written (the child script exits before its own file).

```powershell
# Clean audit: default dated report dir; report written on both paths.
pwsh -NoProfile -File tools/dev.ps1 audit
# Explicit report dir and consolidated agent report path.
pwsh -NoProfile -File tools/dev.ps1 audit -ReportDir tools/.analysis/runs/audit-manual -SaveTo tools/.analysis/runs/audit-manual/audit-for-agent.md
# Enumeration only: no dotnet list and no directory creation.
pwsh -NoProfile -File tools/dev.ps1 audit -List
just audit
just audit-list
```

The default `docs/prompt/0.1.12` from `tools/dev-lib/audit.ps1` is intentionally
never used as a wrapper default. No secrets are read or written by this command.

### bench

bench — BenchmarkDotNet campaign via tools/Benchmarks/CsSshClient.Benchmarks.csproj.
Switches: `-Filter '*'` (default), `-Project <repo-relative csproj>`.
Time: ~3-4 min for `-Filter '*'` (13 cases, BDN baseline 204 s); filtered cases ~10-60 s.
Report: tools/.bench/runs/<stamp>/bench-for-agent.md incl. baseline from docs/project-prompts/0.1.20/results.md.

```powershell
# Full 13-case suite; -Filter is a BenchmarkDotNet name filter.
pwsh -NoProfile -File tools/dev.ps1 bench -Filter '*'
# One case; -Project points at the standalone harness csproj.
pwsh -NoProfile -File tools/dev.ps1 bench -Filter '*CommandLineParser*'
just bench -Filter '*'
```

Release-only, not in `CsSshClient.slnx`. Benchmark classes must stay unsealed
(BDN generates subclasses). Raw `BenchmarkDotNet.Artifacts/` stay gitignored.

### build

build — self-contained publish into `release/debug` (Debug) or `release/prod` (Release).
Switches: `-Config Debug|Release|Both` (default Debug), `-Rid win-x64` (default),
`-List` (enumeration only). `-List` conflicts with `-Config`/`-Rid`.
Time: ~45-60 s (Debug); `Both` roughly doubles.
Emits `build-ok config=... rid=... exe=... files=... version=...` after an apphost `-V` check.

```powershell
# Debug publish; -Config selects Debug|Release|Both, -Rid the runtime identifier.
pwsh -NoProfile -File tools/dev.ps1 build -Config Debug
# Both configurations in one pass for win-x64.
pwsh -NoProfile -File tools/dev.ps1 build -Config Both -Rid win-x64
# Enumeration only: allowed configs and the default RID; no publish.
pwsh -NoProfile -File tools/dev.ps1 build -List
just build -Config Release -Rid win-x64
just build-release
```

`Both` builds Debug and Release in one pass. The apphost is launched with `-V`
as a post-publish smoke check; a missing apphost or non-zero launch aborts.

Before publishing, a running client whose executable lives under the target
output (`release/debug` or `release/prod`) is detected by path. The wrapper
signals it (`Global\CsSshClient_DumpAndExit` on Windows, SIGUSR1 on Unix), waits
bounded, verifies exit, and only then force-kills as a recorded fallback — so
`MSB3021` (file in use) is no longer the first symptom. If the client still
holds the DLLs, `build` emits an actionable `ERROR` with the PID and the
platform signal command; re-run after it exits. Manual kill + rerun remains an
immediate workaround.

### check

check - local quality gate meta-command: lint, build, format, analyze,
quality-report, test and check-skipped-tests in one run.
Switches: `-Config Debug|Release|Both` (default Debug, forwarded to `build`),
`-Severity` (forwarded to `format`). Stops reporting on the first failing step;
optional tools or absent TRX artifacts are reported as SKIP (soft fail).
Example: pwsh -NoProfile -File tools/dev.ps1 check

```powershell
pwsh -NoProfile -File tools/dev.ps1 check
pwsh -NoProfile -File tools/dev.ps1 check -Config Release
```

`test -All` writes TRX files into `tools/.analysis/runs/<stamp>-check/trx/`,
which `check-skipped-tests` audits against `tools/skip-allowlist.json`.
The consolidated verdict is written to
`tools/.analysis/runs/<stamp>-check/check-for-agent.md`.

### check-skipped-tests

check-skipped-tests - audit TRX `NotExecuted` results against
`tools/skip-allowlist.json` (name/namePattern, reason, workItem, expires).
Switches: `-TrxPath <path.trx>` (required, repeatable),
`-AllowlistPath <path>` (default `tools/skip-allowlist.json`).
Untracked, expired or invalid allowlist entries exit 1.
Example: pwsh -NoProfile -File tools/dev.ps1 check-skipped-tests -TrxPath <path.trx>

```powershell
pwsh -NoProfile -File tools/dev.ps1 check-skipped-tests -TrxPath tools/.analysis/runs/<stamp>-check/trx/<file>.trx
pwsh -NoProfile -File tools/dev.ps1 check-skipped-tests -TrxPath a.trx, b.trx -AllowlistPath tools/skip-allowlist.json
just check-skipped-tests -- -TrxPath <path.trx>
```

### clean

clean — dry-run removal of dated run artifacts under tools/.{fuzz,profile,bench,analysis}/.
Switches: `<target> fuzz|profile|bench|analyze|all`, `-OlderThanDays 7`,
`-List`, `-Apply`, `-DeleteRun <stamp-prefix>`. `-List` conflicts with
`-Apply`/`-DeleteRun`; `-DeleteRun` conflicts with `-OlderThanDays`; `-Apply`
requires a target (`all` is allowed). Empty target with `-List` lists all targets.
Time: < 1 s (dry-run); `-Apply` scales with deleted files.
Default = dry-run (`clean-plan` / `CANDIDATE` lines); `-Apply` performs deletion
and prints `DELETED <path>`; 0 candidates prints `NONE ...`.

```powershell
# List dated runs for every target within the 7-day cutoff (no target = all).
pwsh -NoProfile -File tools/dev.ps1 clean -List
# List fuzz runs older than 1 day; -OlderThanDays is honored by -List.
pwsh -NoProfile -File tools/dev.ps1 clean fuzz -List -OlderThanDays 1
# Dry-run all targets with a 7-day cutoff, then apply the same selection.
pwsh -NoProfile -File tools/dev.ps1 clean all -OlderThanDays 7
pwsh -NoProfile -File tools/dev.ps1 clean all -OlderThanDays 7 -Apply
# Delete one run by stamp prefix (cannot combine with -OlderThanDays or -List).
pwsh -NoProfile -File tools/dev.ps1 clean fuzz -DeleteRun 20261127-083631 -Apply
just clean all -OlderThanDays 7
just clean-apply all -OlderThanDays 7
just clean-list fuzz -OlderThanDays 1
```

Age comes from the stamp in a run name (`yyyyMMdd-HHmmss`), with the directory's
`LastWriteTime` as fallback; this avoids `candidates=0` when a run was touched
after its stamp date. HARD EXCLUSIONS (never deleted): `fuzz-seeds`,
`fuzz-corpus`, `fuzz-findings`, `perfview`, `libfuzzer-dotnet-windows.exe`,
`libfuzzer-dotnet-debian`, `libfuzzer-dotnet-ubuntu`, `.wine`/`wine-prefix`,
`BenchmarkDotNet.Artifacts`.

### conformance

conformance — xterm escape-sequence conformance report with ANSI stripped.
Switches: `-Config Debug|Release` (default Debug), `-Filter <substring>` (printed
lines only; the runner has no CLI args), `-Strict` (coverage must be 100% and no
`error`/`crash:` lines), `-SaveTo`/`-OutputPath`, `-List` (fixture count,
baseline; read-only).
Time: ~5-15 s. End: `coverage: N/M` plus per-fixture FAIL lines; default is
report-only (exit 0), `-Strict` exits 2 when coverage is below 100%. Current
coverage is 76/76 (the spec's 16/76 was the 0.1.8 baseline). `not implemented`
rows never count as failures.

```powershell
# Report-only baseline run; prints coverage and all fixture status lines.
pwsh -NoProfile -File tools/dev.ps1 conformance
# Strict gate: passes at the current 76/76; fails if coverage regresses.
pwsh -NoProfile -File tools/dev.ps1 conformance -Strict -Config Release
# Print only lines matching a fixture name; full output still goes to the report.
pwsh -NoProfile -File tools/dev.ps1 conformance -Filter sgr
# Enumeration only: no dotnet run.
pwsh -NoProfile -File tools/dev.ps1 conformance -List
just conformance
just conformance-list
```

The runner is `tools/XtermEscapeSequenceRunner`; agent report is
`tools/.analysis/runs/<stamp>-conformance/conformance-for-agent.md`.

### dump-capture

dump-capture — capture a native crash dump (`.dmp`) for faults that never reach
managed code (access violations in Skia/graphics drivers). Managed crashes are
already covered by the in-app handlers (`--crash-dump`, `--test-crash`).
Switches: `-DumpDir <path>` (default `tools/.dumps`), `-DumpCount <n>`
(default 1), `-Seconds <n>` (attachment bound, default 60), `-AppPath <exe>`
(default the Debug Desktop exe), `-AppArgs <string[]>` (default
`--foreground --test-crash=bg`), `-DryRun`, `-ApplyWer`, `-RemoveWer`.
Example: pwsh -NoProfile -File tools/dev.ps1 dump-capture -DryRun
Time: dry run < 1 s; a real capture ~2-10 s plus dump write time.

```powershell
# Show the resolved procdump path and exact command without launching anything.
pwsh -NoProfile -File tools/dev.ps1 dump-capture -DryRun
# Capture one full-memory dump of a forced background-thread crash.
pwsh -NoProfile -File tools/dev.ps1 dump-capture
# Print both recipes when procdump is not configured.
pwsh -NoProfile -File tools/dev.ps1 dump-capture
# Apply / remove the per-image WER LocalDumps key (elevated, prints commands first).
pwsh -NoProfile -File tools/dev.ps1 dump-capture -ApplyWer
pwsh -NoProfile -File tools/dev.ps1 dump-capture -RemoveWer
just dump-capture
```

procdump is resolved by `Resolve-ExternalTool` (see `docs/references.md`):
`-ExplicitPath` > `CSSH_PROCDUMP_PATH` > `tools/tools-config.local.json` >
`tools/tools-config.json` > `PATH`. Nothing is installed automatically; when no
tool is found the command prints the Sysinternals download URL and the WER
`LocalDumps` snippet (HKLM-only, administrator required, per-image key so other
apps keep their defaults). Dumps are full-memory and large; `tools/.dumps` is
gitignored. This is a manual diagnostic, never a test gate.

### format

format — check-only `dotnet format --verify-no-changes` gate; never rewrites files.
Switches: `-Severity warn` (default).
Time: ~5-20 s.
Exit: 0 clean, 2 would change, 1/3/4 tool failure. Report: format-for-agent.md in newest .analysis run dir.

```powershell
# Verify first-party files; -Severity sets the minimum diagnostic severity.
pwsh -NoProfile -File tools/dev.ps1 format
pwsh -NoProfile -File tools/dev.ps1 format -Severity warn
just format
```

Vendored `XtermEngine/` is excluded explicitly; include/exclude folder paths need
trailing separators. No `--include-generated`.

### fuzz

fuzz — SharpFuzz/libFuzzer campaign; writes tools/.fuzz/runs/<stamp>-<target>/.
Switches: `-Target terminal|cli|json|agent|sshconfig|all` (default terminal),
`-Seconds 60` (libFuzzer wall-clock budget), `-MaxLen 65536` (max input bytes),
`-List` (list targets). `-List` conflicts with `-Seconds`/`-MaxLen`; `-Target`
may filter the listing.
Time: ~1.5-2 min at defaults; `-Seconds 1200` ~20-22 min; a crash ends early.
End: stdout `NO FINDINGS`/`FINDINGS` + `findings-for-agent.md` (requested_seconds,
elapsed_seconds, result, exit_code), campaign.log final SUMMARY, findings/ artifacts.

```powershell
# Campaign against the vendored parser; -Target selects the registry entry,
# -Seconds is the wall-clock budget and -MaxLen caps input bytes.
pwsh -NoProfile -File tools/dev.ps1 fuzz -Target terminal -Seconds 60 -MaxLen 65536
# Every enabled target sequentially; -Seconds applies to each campaign.
pwsh -NoProfile -File tools/dev.ps1 fuzz -Target all -Seconds 1200
# Enumeration only: name/enabled/seeds/corpus/description for each target.
pwsh -NoProfile -File tools/dev.ps1 fuzz -List
just fuzz -Target cli -Seconds 60
just fuzz-list
```

`-Target all` iterates the enabled entries of `tools/fuzz-targets.json`; unknown
or disabled targets fail fast. Instrumentation is allowlist-only
(Core/Terminal/Ssh). `findings-for-agent.md` stamps source commit, publish time,
requested vs actual elapsed and `stale_binaries` (publish older than the newest
commit touching instrumented sources) so stale binaries are not read as a new
regression.

**Engine selection (0.1.31).** `tools/fuzz-config.json` maps
`engine.platforms.windows` to `libfuzzer-dotnet-windows.exe` and
`engine.platforms.linux` to `libfuzzer-dotnet-debian` (release
`v2025.05.02.0904`; `libfuzzer-dotnet-ubuntu` is the documented glibc sibling).
The campaign script detects the OS, downloads the selected asset and sets `+x` on
Linux. If the native asset cannot be obtained, the Windows engine is launched
through wine only when `wine --version` is detected dynamically; otherwise the
run fails with an explicit unsupported-on-Linux notice (no Windows PE attempt).
No `-Platform` switch exists; the resolved engine and launcher are logged. The
published driver apphost is resolved as `CsSshClient.Fuzz.exe` first, with the
extensionless Linux apphost as fallback; `fuzz-repro` uses the same resolution.

**Fuzz time and completion.** `-Seconds N` is passed to libFuzzer as
`-max_total_time=N` — a wall-clock budget for the fuzzing loop, not a guarantee
of exact duration. The engine resolves it as CLI (`-Seconds`) > per-target
`overrides.seconds` in `tools/fuzz-targets.json` > global `defaults.seconds` in
`tools/fuzz-config.json`; with no CLI value (or `-Seconds 0`) the configured
default applies, while `findings-for-agent.md: requested_seconds` records the
CLI number. Self-contained publish + SharpFuzz instrumentation of the allowlist
happen before the libFuzzer timer starts, and a crash (artifact written, exit
77 / deadly signal) stops the campaign early — so `elapsed_seconds` in the
report is the full `dev.ps1 fuzz` step and can be shorter or longer than
`requested_seconds`. Completion is visible in three places:

- stdout: `NO FINDINGS target=<name>` (exit 0) or
  `FINDINGS target=<name> exit=<code> count=<n>`;
- `tools/.fuzz/runs/<stamp>-<target>/findings-for-agent.md`: `result`,
  `exit_code`, `requested_seconds`, `elapsed_seconds`, artifact list and log
  excerpts from that run only;
- `campaign.log` in the same run dir: libFuzzer's final `SUMMARY:` / `Done N
  runs in N sec(s)` lines (or the crash summary).

Findings are written to `findings/` beside the report; replay them with
`tools/dev-lib/fuzz-repro.ps1`. `fuzz-all.ps1` applies the same `-Seconds` to
each enabled target sequentially, so its wall-clock time is roughly the sum of
per-target campaigns plus publish/instrument overhead. Both `dev.ps1 fuzz
-Target all` and `fuzz-all.ps1` finish with a `--- fuzz reports ---` block
listing every report (or campaign log / findings dir) path as `REPORT <path>`.

### fuzz-repro

fuzz-repro — replay a fuzz finding or all five committed seeds with the
uninstrumented driver (no libFuzzer campaign).
Switches: `-Target <name>` + `-InputFile <path>` for one replay, `-All` for the
batch, `-List` (catalog). `-All` conflicts with `-Target`/`-InputFile`.
Time: ~10-20 s per input (uninstrumented `dotnet build` + one run); `-All` about
5x that. End: `REPRO-CLEAN`/`REPRO-CRASH` per input; `-All` prints
`REPLAY target=<t> seed=<path> exit=<code>` per case + `REPLAY-ALL cases=5
passed=N failed=M` (exit 0 all clean / 2 any failure).

```powershell
# Batch smoke: five committed seeds in fixed order, aggregate exit code.
pwsh -NoProfile -File tools/dev.ps1 fuzz-repro -All
# Single finding replay: file FIRST is a SharpFuzz requirement.
pwsh -NoProfile -File tools/dev.ps1 fuzz-repro -Target terminal -InputFile tools/fuzz-findings/terminal/crash-...
# Enumeration only: the five seed targets and paths; no driver build.
pwsh -NoProfile -File tools/dev.ps1 fuzz-repro -List
just fuzz-repro-all
```

The standalone script `tools/dev-lib/fuzz-repro.ps1` keeps the same switches for
direct triage; dev.ps1's front end only forwards arguments. Never pass a
passphrase or secret as an input path.

### glyph-audit

glyph-audit - run Desktop glyph harness smoke tests (work item 1215) and store
TRX/log artifacts under `artifacts/glyph-harness/` (gitignored).
Switches: `-Config Debug|Release` (default Debug),
`-Filter <xUnitFilter>` (default `FullyQualifiedName~GlyphHarnessSmokeTests`),
`-List` (read-only).
Example: pwsh -NoProfile -File tools/dev.ps1 glyph-audit

```powershell
pwsh -NoProfile -File tools/dev.ps1 glyph-audit
pwsh -NoProfile -File tools/dev.ps1 glyph-audit -Config Release
pwsh -NoProfile -File tools/dev.ps1 glyph-audit -List
just glyph-audit
```

The implementation lives in `tools/dev-lib/glyph-audit.ps1`; the legacy
standalone `tools/glyph-audit.ps1` duplicate was removed in 0.2.36.

### install-hooks

install-hooks — set `git config core.hooksPath tools/hooks`.
Example: pwsh -NoProfile -File tools/dev.ps1 install-hooks
Time: < 1 s (one `git config` write).
The hook converts bare LF to CRLF in staged first-party text files, then runs
`sonar hook git-pre-commit` to scan staged files for secrets (skips the Sonar
step with a warning when `sonar` is not on `PATH`; `gitleaks` stays manual).

```powershell
# Install the version-controlled pre-commit hook (one git config write).
pwsh -NoProfile -File tools/dev.ps1 install-hooks
just install-hooks
git config --get core.hooksPath
```

The hook itself stays at `tools/hooks/pre-commit`; it runs
`tools/hooks/Normalize-LineEndings.ps1` (fixed path) and then the Sonar
pre-commit secret scan.

### lint

lint — PSScriptAnalyzer gate over first-party PowerShell (no `-Fix`).
Switches: `-Path <dir|file>` (default `tools`), `-Severity Error|Warning|Information|All`
(default Error+Warning), `-Settings <psd1>` (default
`tools/psscriptanalyzer-settings.psd1`), `-List` (active/suppressed rules;
read-only), `-SaveTo`/`-OutputPath` (consolidated `lint-for-agent.md`).
Time: ~3-8 s. End: `PASS lint scope=tools findings=0` (exit 0) or `FAIL <rule>
<file>:<line> <message>` lines + counts (exit 2). Missing module -> friendly
`ERROR`, exit 2, no auto-install.

```powershell
# Gate with the project settings; WriteHost/no-BOM are justified suppressions.
pwsh -NoProfile -File tools/dev.ps1 lint
# Read-only rule/suppression catalog; no scan artifacts.
pwsh -NoProfile -File tools/dev.ps1 lint -List
# Save the findings report for an agent.
pwsh -NoProfile -File tools/dev.ps1 lint -SaveTo tools/.analysis/runs/lint.md
just lint
just lint-list
```

Never use PSScriptAnalyzer `-Fix`: it would rewrite intentional plain-output and
no-BOM conventions. `PSAvoidAssignmentToAutomaticVariable` sites were reviewed
manually in 0.1.30 and renamed to `$childArgs` where they were child argv vectors.

### linux-parity

linux-parity — collect Windows host state (host OS, SDKs/runtimes/global tools/git/env,
0.2.35 dev tooling, RIDs, dev commands, test groups, fuzz engine/config, NuGet refs)
and emit a Debian 13 / Fedora build-test setup checklist.
Switches: `-OutputPath <path>` (default tools/.parity/runs/<stamp>-linux-parity.md).
Example: pwsh -NoProfile -File tools/dev.ps1 linux-parity
Time: ~1-3 s. Output ends with `linux-parity-ok report=<path>`.
Use the report with [`dev-linux.md`](dev-linux.md).

```powershell
# Collect host state into a dated gitignored report and print its path.
pwsh -NoProfile -File tools/dev.ps1 linux-parity
# Explicit report path (absolute or repo-relative).
pwsh -NoProfile -File tools/dev.ps1 linux-parity -OutputPath docs/parity.md
just linux-parity
```

The collector itself is `tools/dev-lib/collect-linux-parity.ps1` (user-added
helper, integrated in 0.1.28). With no `-OutputPath` it prints the report to
stdout; through `dev.ps1` the report is written to a dated, gitignored
`tools/.parity/runs/` file and its path is printed. `SSH_AUTH_SOCK` is never
copied verbatim (Linux uses a Unix socket path, not a Windows pipe); URL credentials
and proxy query tokens are redacted in both env values and probe output. Native
UTF-16LE/NUL output (e.g. `wsl --version`) is decoded and stripped so the
UTF-8 no-BOM report stays plain text.

### profile

profile — capture dotnet-trace/counters/gcdump/dump from a running process.
Switches: `-Mode trace|counters|gcdump|dump|all` (default all), `-ProcessId 0`,
`-ProcessName CsSshClient`, `-Seconds 20`, `-List` (list modes). `-List`
conflicts with all capture switches.
Time: ~30-90 s for `-Mode all -Seconds 20` (capture + tool startup + conversion).
Report: tools/.profile/runs/<stamp>-<mode>-<target>/profile-for-agent.md.
Caveat: `dotnet-dump collect` briefly pauses the target — local/manual use only.

```powershell
# Capture all four modes for 20 s from PID 1234; -Mode selects the capture set.
pwsh -NoProfile -File tools/dev.ps1 profile -Mode all -ProcessId 1234 -Seconds 20
# Trace-only capture; -ProcessName resolves the PID when -ProcessId is 0.
pwsh -NoProfile -File tools/dev.ps1 profile -Mode trace -ProcessName CsSshClient -Seconds 12
# Enumeration only: allowed -Mode values and their purpose.
pwsh -NoProfile -File tools/dev.ps1 profile -List
just profile -Mode counters -Seconds 20 -ProcessId 1234
just profile-list
```

Global dotnet diagnostic tools may be absent from `PATH`; the wrappers fall back
to `%USERPROFILE%\.dotnet\tools`. PerfView GCStats converts HTML to Markdown via
`pandoc` when available. PerfView is Windows-only: on Linux it is wrapped in wine
only when `wine --version` is detected dynamically, otherwise the run emits an
unsupported-on-Linux notice and keeps the `dotnet-trace`/SpeedScope evidence.
`dotnet-dump` pauses the target; never use `dump`/`all` inside automated gates.

### quality-report

quality-report - report-only lizard (CCN/NLOC hotspots) + jscpd (C# duplicates)
scan, implemented in `tools/dev-lib/quality-report.ps1` (0.2.34, wired into
`dev.ps1` in 0.2.36).
Switches: `-Path src`, `-CcnThreshold 15`, `-LengthThreshold 80`.
Optional tools missing on PATH are reported as SKIP (never a gate failure).
Example: pwsh -NoProfile -File tools/dev.ps1 quality-report

```powershell
pwsh -NoProfile -File tools/dev.ps1 quality-report
pwsh -NoProfile -File tools/dev.ps1 quality-report -Path src -CcnThreshold 10 -LengthThreshold 60
just quality-report
```

### rig

rig — manual-only wrapper over `tools/RigProbe` against the LAN sshd
(`192.168.0.12:22`, user `testbash`). Not an automated gate: scenarios mutate
remote state. Switches: `-Scenario <substring>` (default all 50), `-Config
Debug|Release` (default Debug), `-DebugLevel 0|1|2|3` (child-only `RIG_DEBUG`),
`-IdentityFile <path[]>` (repeatable, maps `--key`), `-IdentityAgent
none|system|<path>` (maps `--agent`), `-IdentitiesOnly` (requires
`-IdentityFile`), `-SaveTo`/`-OutputPath`, `-List` (39 names + env knobs +
endpoint; no connection).
Time: a few seconds for `-Scenario key|agent`; several minutes for all 39. End:
per-scenario `PASS`/`FAIL` lines, `RIG exit=<n>` and `rig-for-agent.md` (scenario
filter, exit, endpoint, key paths + agent mode only — no passphrases or raw
`SSH_AUTH_SOCK`). Historical baseline 39/39; unreachable rig or missing explicit key ->
friendly `ERROR`, exit 2, no retry.

A running client under `release/debug` is detected before the capture and
signalled the same way as `build`; the report gains
`SIGNAL pid=... signaled=... exited=... forced=...` (or `SIGNAL none`), so an
ignored signal is recorded before any force-kill. `render-png-capture` uses the
explicit-key, agent-free path `plink -batch -ssh -noagent -i <ppk>` (default
`C:\cygwin64\home\msokolowski\.ssh\id_ed25519_alab.ppk`, overridable with
`-IdentityFile`) and is the only scenario needing headless Skia. `RigProbe` is
not in `CsSshClient.slnx`: build it explicitly with
`dotnet build tools/RigProbe/RigProbe.csproj -c Debug` before
`dotnet run --no-build --project tools/RigProbe/RigProbe.csproj -c Debug -- render-png-capture`.

```powershell
# Enumeration only: all 39 names, endpoint, auth knobs; no connection.
pwsh -NoProfile -File tools/dev.ps1 rig -List
# Key + agent auth on the key scenarios (explicit key path must exist).
pwsh -NoProfile -File tools/dev.ps1 rig -Scenario key -IdentityFile tools/RigProbe/testdata/id_ed25519 -IdentityAgent system -IdentitiesOnly
# Three agent scenarios; each keeps its own SSH_AUTH_SOCK semantics.
pwsh -NoProfile -File tools/dev.ps1 rig -Scenario agent -DebugLevel 1
just rig -Scenario agent
just rig-list
```

Agent-specific scenarios (`agent-custom-pipe`, `agent-system-listing`,
`agent-fallback`) override wrapper agent mode with their own socket handling;
`-IdentityAgent <path>` therefore applies to ordinary scenarios only. Host,
port, user and password are compile-time RigProbe constants and cannot be
overridden by this wrapper.

### test

test — build then run all tests, logical groups, a name filter, or list/save results.
Switches: `-All`, `-Group <name>` (repeatable, from tools/test-groups.json),
`-Test <FullyQualifiedName substring>`, `-ListGroups`, `-SaveTo <path>` (alias
`-OutputPath`), `-NoRender`. `-ListGroups` conflicts with `-All`/`-Group`/`-Test`;
`-All` conflicts with `-Group`/`-Test`; `-Group` conflicts with `-Test`.
Time: ~1 min for one group (build ~50 s + tests); `-All` ~2-3 min.
Logs: tools/.analysis/logs/test-<group>-<stamp>.log; exit 0 pass / 1 fail.

```powershell
# Whole solution suite; -All is mutually exclusive with group/name selectors.
pwsh -NoProfile -File tools/dev.ps1 test -All
# One logical group; -Group is repeatable and resolved via tools/test-groups.json.
pwsh -NoProfile -File tools/dev.ps1 test -Group terminal-parser
pwsh -NoProfile -File tools/dev.ps1 test -Group core -Group ssh
# One test by FullyQualifiedName substring (cannot combine with -Group).
pwsh -NoProfile -File tools/dev.ps1 test -Test KeyMapper
# List all 15 groups without building; -ListGroups is query-only.
pwsh -NoProfile -File tools/dev.ps1 test -ListGroups
# Run and save raw output + summary; -NoRender keeps summary plain on a TTY.
pwsh -NoProfile -File tools/dev.ps1 test -Test KeyMapper -SaveTo tools/test-results.md -NoRender
just test
just test-group terminal-parser
just test-one KeyMapper
just test-groups
just test-save tools/test-results.md
```

Without `-All`, `-Group`, `-Test` or `-ListGroups` the command fails fast. A group
with no matching tests is reported as FAIL. Plain `PASS/FAIL group=...` lines are
always printed; the markdown summary is rendered with `Show-Markdown` only on an
interactive terminal. `-SaveTo`/`-OutputPath` writes raw dotnet output plus the
summary to one consolidated file (parent directories are created).

## Agent-facing outputs

| Command | Report path (under repo root) |
|---|---|
| fuzz | `tools/.fuzz/runs/<stamp>-<target>/findings-for-agent.md` |
| profile | `tools/.profile/runs/<stamp>-<mode>-<target>/profile-for-agent.md` |
| bench | `tools/.bench/runs/<stamp>/bench-for-agent.md` |
| analyze | `tools/.analysis/runs/<stamp>-<mode>/analyze-for-agent.md` |
| format | newest `tools/.analysis/runs/<stamp>-*/format-for-agent.md` |
| lint | `tools/.analysis/runs/<stamp>-lint/lint-for-agent.md` (via `-SaveTo`) |
| audit | `tools/.analysis/runs/<stamp>-audit/audit-for-agent.md` |
| conformance | `tools/.analysis/runs/<stamp>-conformance/conformance-for-agent.md` |
| rig | `tools/.analysis/runs/<stamp>-rig/rig-for-agent.md` |
| agent-env | stdout, or `-SaveTo` path (`agent-env-for-agent.md` for `-SaveTo .`) |
| test | `tools/.analysis/logs/test-<group>-<stamp>.log` (+ `-SaveTo` consolidated file) |
| linux-parity | `tools/.parity/runs/<stamp>-linux-parity.md` |
| check | `tools/.analysis/runs/<stamp>-check/check-for-agent.md` |

Reports are printed to stdout and written via `Write-Report`, so they are
paste-ready for a coding agent. All run directories are gitignored.

## `just` wrapper

`just --list` shows recipes with descriptions naming value ranges and pointing
here for the full switch set. Recipe parameters are positional and forwarded to
`dev.ps1` verbatim (e.g. `just build -Config Release -Rid win-x64`), so the
recipe feels like calling `dev.ps1` directly. Appending `help` to any recipe,
`just help <command>` and `just command-help <command>` all print the same
per-command help text. `just dev <command> [args]` is a raw passthrough for any
`dev.ps1` call. With no arguments, `just clean` lists all dated runs and
`just test` runs the full suite.

Recipes: `build`, `build-release`, `build-list`, `fuzz`, `fuzz-list`,
`fuzz-repro-all`, `fuzz-repro-list`, `profile`, `profile-list`, `bench`,
`analyze`, `analyze-list`, `format`, `lint`, `lint-list`, `audit`, `audit-list`,
`conformance`, `conformance-list`, `rig`, `rig-list`, `agent-env`, `clean`,
`clean-apply`, `clean-list`, `test`, `test-group`, `test-one`, `test-groups`,
`test-save`, `install-hooks`, `linux-parity`, `glyph-audit`, `quality-report`,
`check-skipped-tests`. Aliases: `b` = build,
`t` = test, `f` = fuzz. Install with `winget install --id Casey.Just --exact`
(1.59.0); on Linux see [`dev-linux.md`](dev-linux.md).

## Gotchas (0.1.19–0.1.30)

- libFuzzer flags are `-name=value`; pwsh native argument passing is set to `Windows` so the quoted form is not rewritten.
- SharpFuzz replay reads `args[1]` as the input path: file FIRST, `--target=<name>` second.
- C# hex escapes are greedy: `"\x1bc"` is U+01BC; concatenate `"\x1b" + "c"`.
- PerfView CLI: `/NoGui UserCommand GCStats <trace>` (qualifiers first, no dash on the command token); on Linux use `dotnet-trace`/`dotnet-gcdump` + SpeedScope.
- SpeedScope 1.25.0 via `bun add -g`.
- Roslynator `--projects` takes multiple values after one flag; Gate filters hidden diagnostics from excluded scopes.
- `dotnet format` include/exclude folder paths need trailing separators; vendored code stays pristine.
- Stale instrumented binaries: compare publish time against the newest commit touching instrumented sources, not HEAD (docs-only commits cause false `stale_binaries: true`).
- `fuzz-all.ps1` calls the fuzz engine directly, so it does not produce `findings-for-agent.md` provenance headers; only `dev.ps1 fuzz` does.
- Help is emitted as plain text when stdout is redirected (pipes, `just`, agents); `Show-Markdown` renders only on an interactive TTY.
- Line endings: `* text=auto eol=crlf`; install the hook once per clone.
- PSScriptAnalyzer settings suppress only WriteHost (plain/agent output) and BOM (no-BOM convention); never use `-Fix`.
- `dotnet build ... | Out-Null` can hang: orphaned MSBuild nodes keep the pipe open; redirect to a log file instead (0.1.30 fuzz-repro).
- Conformance coverage is 76/76 today (the spec's 16/76 was the 0.1.8 baseline); `-Strict` passes at 100% only.
- `rig` is manual-only and needs the LAN sshd; explicit `-IdentityAgent <path>` is overridden inside the three agent scenarios by their own `SSH_AUTH_SOCK`.
- `agent-env` emits identical key names on Windows/Linux; missing tools are `absent`, never installed.






