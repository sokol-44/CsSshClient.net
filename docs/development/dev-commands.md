# Developer commands (0.1.28)

`tools/dev.ps1` is the single source of truth for developer workflows. Humans may
use the optional `just` wrapper (`just --list`) instead of calling PowerShell
directly. Command bodies live in `tools/dev-lib/<command>.ps1`; shared helpers
and docs-derived help live in `tools/dev-lib/_common.ps1`. Standalone tool
scripts (fuzz engine, profiler, analyzers, publish, audit) also live in
`tools/dev-lib/`; data/config stay in `tools/`.

## Command line

```
pwsh -NoProfile -File tools/dev.ps1 <command> [switches]
pwsh -NoProfile -File tools/dev.ps1 <command> help
pwsh -NoProfile -File tools/dev.ps1 help
pwsh -NoProfile -File tools/dev.ps1 -Help
just <recipe> [args]
```

<!-- help:start general -->
dev.ps1 commands: build fuzz profile bench analyze format clean test install-hooks linux-parity
Help per command: pwsh -NoProfile -File tools/dev.ps1 <command> help
Full documentation: docs/development/dev-commands.md
Wrapper: just --list / just help
<!-- help:end general -->

| Command | Purpose | Primary switches |
|---|---|---|
| `build` | Self-contained publish under `release/` + apphost `-V` check | `-Config`, `-Rid` |
| `fuzz` | SharpFuzz/libFuzzer campaign + agent findings report | `-Target`, `-Seconds`, `-MaxLen` |
| `profile` | dotnet-trace/counters/gcdump/dump capture + agent report | `-Mode`, `-ProcessId`, `-ProcessName`, `-Seconds` |
| `bench` | BenchmarkDotNet campaign + agent report | `-Filter`, `-Project` |
| `analyze` | Roslynator Triage/Gate after a Debug build | `-AnalyzeMode`, `-Projects` |
| `format` | `dotnet format --verify-no-changes` gate (check only) | `-Severity` |
| `clean` | Dry-run/apply removal of dated run artifacts | `<target>`, `-OlderThanDays`, `-List`, `-Apply`, `-DeleteRun` |
| `test` | Full suite or logical group / name filter | `-All`, `-Group`, `-Test` |
| `install-hooks` | Point `core.hooksPath` at `tools/hooks` | none |
| `linux-parity` | Windows host state + Debian 13 dev-env checklist | `-OutputPath` |

## Switches

Values apply only to the commands listed. Defaults match `tools/dev.ps1 param(...)`.

| Switch | Default | Allowed / form | Commands | Description |
|---|---|---|---|---|
| `-Config` | `Debug` | `Debug\|Release\|Both` | build | Publish configuration; `Both` writes `release/debug` and `release/prod`. |
| `-Rid` | `win-x64` | RID string | build | Self-contained runtime identifier. |
| `-Target` | `terminal` | `terminal\|cli\|json\|agent\|sshconfig\|all` | fuzz | Fuzz target registry entry; `all` = every enabled target. |
| `-Seconds` | `60` | int | fuzz, profile | Campaign duration / capture duration. |
| `-MaxLen` | `65536` | int | fuzz | Maximum input length fed to libFuzzer. |
| `-Mode` | `all` | `trace\|counters\|gcdump\|dump\|all` | profile | Capture set. |
| `-ProcessId` | `0` | int (0 = resolve by name) | profile | Target process id. |
| `-ProcessName` | `LightSshClient` | string | profile | Process name used when `-ProcessId 0`. |
| `-Filter` | `*` | BDN filter string | bench | Benchmark filter, e.g. `*CommandLineParser*`. |
| `-Project` | `tools/Benchmarks/LightSshClient.Benchmarks.csproj` | repo-relative path | bench | Benchmark harness project. |
| `-AnalyzeMode` | `Gate` | `Gate\|Triage` | analyze | Gate = warning/error only; Triage = hidden severity (diagnostics found). |
| `-Projects` | `LightSshClient.Core,LightSshClient.Ssh,LightSshClient.Desktop` | comma-separated | analyze | Roslynator `--projects` scope. |
| `-Severity` | `warn` | severity string | format | `dotnet format --severity`. |
| `<target>` (position 1) | empty | `fuzz\|profile\|bench\|analyze\|all` | clean | Which dated run dirs to consider. |
| `-OlderThanDays` | `7` | int | clean | Age cutoff in days. |
| `-List` | off | switch | clean | List dated run dirs only. |
| `-Apply` | off | switch | clean | Actually delete (default is dry-run). |
| `-DeleteRun` | empty | stamp prefix | clean | Delete one run by prefix instead of by age. |
| `-All` | off | switch | test | Run the whole solution test suite. |
| `-Group` | empty | group names from `tools/test-groups.json` | test | Logical test groups; repeatable. |
| `-Test` | empty | `FullyQualifiedName` substring | test | Single-test filter. |
| `-OutputPath` | empty | absolute or repo-relative path | linux-parity | Report file; default `tools/.parity/runs/<stamp>-linux-parity.md`. |
| `-Help` | off | switch | all | Show help (equivalent to no args / `<cmd> help`). |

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
| `clean` | `-OlderThanDays 7` | < 1 s | Directory scan; `-Apply` time scales with deleted files. |
| `test` | `-Group core` | ~1 min | Build (~50 s) + group; `-All` ~2-3 min (Ssh timeout flake adds ~10 s). |
| `install-hooks` | default | < 1 s | One `git config` write. |
| `linux-parity` | default | ~1-3 s | Host probes (`dotnet --list-*`, `git`, csproj XML scan). |

## Examples

### build

<!-- help:start build -->
build — self-contained publish into `release/debug` (Debug) or `release/prod` (Release).
Switches: -Config Debug|Release|Both (default Debug), -Rid win-x64 (default).
Example: pwsh -NoProfile -File tools/dev.ps1 build -Config Both
Time: ~45-60 s (Debug); Both roughly doubles.
Emits `build-ok config=... rid=... exe=... files=... version=...` after an apphost `-V` check.
<!-- help:end build -->

```powershell
pwsh -NoProfile -File tools/dev.ps1 build -Config Debug
pwsh -NoProfile -File tools/dev.ps1 build -Config Both -Rid win-x64
just build config=Release rid=win-x64
just build-release
```

`Both` builds Debug and Release in one pass. The apphost is launched with `-V`
as a post-publish smoke check; a missing apphost or non-zero launch aborts.

### fuzz

<!-- help:start fuzz -->
fuzz — SharpFuzz/libFuzzer campaign; writes tools/.fuzz/runs/<stamp>-<target>/.
Switches: -Target terminal|cli|json|agent|sshconfig|all (default terminal), -Seconds 60, -MaxLen 65536.
Example: pwsh -NoProfile -File tools/dev.ps1 fuzz -Target terminal -Seconds 60
Time: -Seconds N is libFuzzer -max_total_time (wall-clock campaign budget, default 60); publish/instrument runs before the timer, a crash ends the run early. Rough total ~1.5-2 min at default; -Seconds 1200 ~20-22 min.
End: stdout NO FINDINGS/FINDINGS + findings-for-agent.md (requested_seconds, elapsed_seconds, result, exit_code), campaign.log final SUMMARY, findings/ artifacts.
Fuzz all: final `--- fuzz reports ---` block prints `REPORT <path>` for every target (and fuzz-all.ps1 logs/findings dirs).
Report: findings-for-agent.md (provenance headers, artifact SHA256, replay commands, log excerpts).
Replay: pwsh -NoProfile -File tools/dev-lib/fuzz-repro.ps1 -Target <target> -InputFile <artifact>.
<!-- help:end fuzz -->

```powershell
pwsh -NoProfile -File tools/dev.ps1 fuzz -Target terminal -Seconds 60 -MaxLen 65536
pwsh -NoProfile -File tools/dev.ps1 fuzz -Target all -Seconds 1200
just fuzz target=cli seconds=60
```

`-Target all` iterates the enabled entries of `tools/fuzz-targets.json`; unknown
or disabled targets fail fast. Instrumentation is allowlist-only
(Core/Terminal/Ssh). `findings-for-agent.md` stamps source commit, publish time,
requested vs actual elapsed and `stale_binaries` (publish older than the newest
commit touching instrumented sources) so stale binaries are not read as a new
regression.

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
listing every report (or campaign log / findings dir) path as
`REPORT <path>`.

### profile

<!-- help:start profile -->
profile — capture dotnet-trace/counters/gcdump/dump from a running process.
Switches: -Mode trace|counters|gcdump|dump|all (default all), -ProcessId 0, -ProcessName LightSshClient, -Seconds 20.
Example: pwsh -NoProfile -File tools/dev.ps1 profile -Mode all -ProcessId <pid> -Seconds 20
Time: ~30-90 s for -Mode all -Seconds 20 (capture + tool startup + conversion).
Report: tools/.profile/runs/<stamp>-<mode>-<target>/profile-for-agent.md.
Caveat: dotnet-dump collect briefly pauses the target — local/manual use only.
<!-- help:end profile -->

```powershell
pwsh -NoProfile -File tools/dev.ps1 profile -Mode all -ProcessId 1234 -Seconds 20
pwsh -NoProfile -File tools/dev.ps1 profile -Mode trace -ProcessName LightSshClient -Seconds 12
just profile mode=counters seconds=20 pid=1234
```

Global dotnet diagnostic tools may be absent from `PATH`; the wrappers fall back
to `%USERPROFILE%\.dotnet\tools`. PerfView GCStats converts HTML to Markdown via
`pandoc` when available. `dotnet-dump` pauses the target; never use `dump`/`all`
inside automated gates.

### bench

<!-- help:start bench -->
bench — BenchmarkDotNet campaign via tools/Benchmarks/LightSshClient.Benchmarks.csproj.
Switches: -Filter '*' (default), -Project <repo-relative csproj>.
Example: pwsh -NoProfile -File tools/dev.ps1 bench -Filter '*CommandLineParser*'
Time: ~3-4 min for -Filter '*' (13 cases, BDN baseline 204 s); filtered cases ~10-60 s.
Report: tools/.bench/runs/<stamp>/bench-for-agent.md incl. baseline from docs/project-prompts/0.1.20/results.md.
<!-- help:end bench -->

```powershell
pwsh -NoProfile -File tools/dev.ps1 bench -Filter '*'
pwsh -NoProfile -File tools/dev.ps1 bench -Filter '*CommandLineParser*'
just bench filter='*'
```

Release-only, not in `LightSshClient.slnx`. Benchmark classes must stay unsealed
(BDN generates subclasses). Raw `BenchmarkDotNet.Artifacts/` stay gitignored.

### analyze

<!-- help:start analyze -->
analyze — Roslynator Triage|Gate after `dotnet build LightSshClient.slnx -c Debug`.
Switches: -AnalyzeMode Gate|Triage (default Gate), -Projects 'A,B,C'.
Example: pwsh -NoProfile -File tools/dev.ps1 analyze -AnalyzeMode Gate
Time: ~1-2 min (Debug build ~50 s + Roslynator pass).
Report: tools/.analysis/runs/<stamp>-<mode>/analyze-for-agent.md; Gate counts warning/error lines only.
<!-- help:end analyze -->

```powershell
pwsh -NoProfile -File tools/dev.ps1 analyze -AnalyzeMode Gate
pwsh -NoProfile -File tools/dev.ps1 analyze -AnalyzeMode Triage -Projects 'LightSshClient.Core,LightSshClient.Ssh'
just analyze mode=Triage
```

`--projects` takes multiple values after ONE flag (repeating the flag errors).
CLI exit 1 includes hidden/suppressed diagnostics in excluded scopes, so Gate
filters file-log lines to `warning|error` severity; Triage expects exit 1.

### format

<!-- help:start format -->
format — check-only `dotnet format --verify-no-changes` gate; never rewrites files.
Switches: -Severity warn (default).
Example: pwsh -NoProfile -File tools/dev.ps1 format
Time: ~5-20 s.
Exit: 0 clean, 2 would change, 1/3/4 tool failure. Report: format-for-agent.md in newest .analysis run dir.
<!-- help:end format -->

```powershell
pwsh -NoProfile -File tools/dev.ps1 format
pwsh -NoProfile -File tools/dev.ps1 format -Severity warn
just format
```

Vendored `XtermEngine/` and `stash/` are excluded explicitly; include/exclude
folder paths need trailing separators. No `--include-generated`.

### clean

<!-- help:start clean -->
clean — dry-run removal of dated run artifacts under tools/.{fuzz,profile,bench,analysis}/.
Switches: <target> fuzz|profile|bench|analyze|all, -OlderThanDays 7, -List, -Apply, -DeleteRun <stamp-prefix>.
Example: pwsh -NoProfile -File tools/dev.ps1 clean all -OlderThanDays 7
Time: < 1 s (dry-run); -Apply scales with deleted files.
Default = dry-run (`clean-plan` / `CANDIDATE` lines); `-Apply` performs deletion.
<!-- help:end clean -->

```powershell
pwsh -NoProfile -File tools/dev.ps1 clean all -List
pwsh -NoProfile -File tools/dev.ps1 clean all -OlderThanDays 7
pwsh -NoProfile -File tools/dev.ps1 clean fuzz -DeleteRun 20261127-083631 -Apply
just clean days=7
just clean-apply days=7
```

HARD EXCLUSIONS (never deleted): `fuzz-seeds`, `fuzz-corpus`, `fuzz-findings`,
`perfview`, `libfuzzer-dotnet-windows.exe`, `BenchmarkDotNet.Artifacts`.

### test

<!-- help:start test -->
test — build then run all tests, logical groups, or a name filter.
Switches: -All, -Group <name> (repeatable, from tools/test-groups.json), -Test <FullyQualifiedName substring>.
Example: pwsh -NoProfile -File tools/dev.ps1 test -Group core
Time: ~1 min for one group (build ~50 s + tests); -All ~2-3 min.
Logs: tools/.analysis/logs/test-<group>-<stamp>.log; exit 0 pass / 1 fail.
<!-- help:end test -->

```powershell
pwsh -NoProfile -File tools/dev.ps1 test -All
pwsh -NoProfile -File tools/dev.ps1 test -Group terminal-parser
pwsh -NoProfile -File tools/dev.ps1 test -Group core -Group ssh
pwsh -NoProfile -File tools/dev.ps1 test -Test KeyMapper
just test
just test-group terminal-parser
just test-one KeyMapper
```

Without `-All`, `-Group` or `-Test` the command fails fast. A group with no
matching tests is reported as FAIL.

### install-hooks

<!-- help:start install-hooks -->
install-hooks — set `git config core.hooksPath tools/hooks`.
Example: pwsh -NoProfile -File tools/dev.ps1 install-hooks
Time: < 1 s (one `git config` write).
The hook converts bare LF to CRLF in staged first-party text files.
<!-- help:end install-hooks -->

```powershell
pwsh -NoProfile -File tools/dev.ps1 install-hooks
just install-hooks
git config --get core.hooksPath
```

The hook itself stays at `tools/hooks/pre-commit` ->
`tools/hooks/Normalize-LineEndings.ps1` (fixed path).

### linux-parity

<!-- help:start linux-parity -->
linux-parity — collect Windows host state (SDKs/runtimes/global tools/git/env,
NuGet refs) and emit a Debian 13 build/test setup checklist.
Switches: -OutputPath <path> (default tools/.parity/runs/<stamp>-linux-parity.md).
Example: pwsh -NoProfile -File tools/dev.ps1 linux-parity
Time: ~1-3 s. Output ends with `linux-parity-ok report=<path>`.
<!-- help:end linux-parity -->

```powershell
pwsh -NoProfile -File tools/dev.ps1 linux-parity
pwsh -NoProfile -File tools/dev.ps1 linux-parity -OutputPath docs/parity.md
just linux-parity
```

The collector itself is `tools/dev-lib/collect-linux-parity.ps1` (user-added
helper, integrated in 0.1.28). With no `-OutputPath` it prints the report to
stdout; through `dev.ps1` the report is written to a dated, gitignored
`tools/.parity/runs/` file and its path is printed. `SSH_AUTH_SOCK` is never
copied verbatim (Linux uses a Unix socket path, not a Windows pipe).

## Agent-facing outputs

| Command | Report path (under repo root) |
|---|---|
| fuzz | `tools/.fuzz/runs/<stamp>-<target>/findings-for-agent.md` |
| profile | `tools/.profile/runs/<stamp>-<mode>-<target>/profile-for-agent.md` |
| bench | `tools/.bench/runs/<stamp>/bench-for-agent.md` |
| analyze | `tools/.analysis/runs/<stamp>-<mode>/analyze-for-agent.md` |
| format | newest `tools/.analysis/runs/<stamp>-*/format-for-agent.md` |
| test | `tools/.analysis/logs/test-<group>-<stamp>.log` |
| linux-parity | `tools/.parity/runs/<stamp>-linux-parity.md` |

Reports are printed to stdout and written via `Write-Report`, so they are
paste-ready for a coding agent. All run directories are gitignored.

## `just` wrapper

`just --list` shows the recipes below with their one-line doc comments; `just`
(alias for `default`) and `just help` forward to the no-argument `dev.ps1`.
Recipes: `build`, `build-release`, `fuzz`, `profile`, `bench`, `analyze`,
`format`, `clean`, `clean-apply`, `test`, `test-group`, `test-one`,
`install-hooks`, `linux-parity`. Aliases: `b` = build, `t` = test, `f` = fuzz. Install with
`winget install --id Casey.Just --exact` (1.59.0).

## Gotchas (0.1.19–0.1.27)

- libFuzzer flags are `-name=value`; pwsh native argument passing is set to `Windows` so the quoted form is not rewritten.
- SharpFuzz replay reads `args[1]` as the input path: file FIRST, `--target=<name>` second.
- C# hex escapes are greedy: `"\x1bc"` is U+01BC; concatenate `"\x1b" + "c"`.
- PerfView CLI: `/NoGui UserCommand GCStats <trace>` (qualifiers first, no dash on the command token).
- `dotnet-trace --format Speedscope`; SpeedScope 1.25.0 via `bun add -g`.
- Roslynator `--projects` takes multiple values after one flag; Gate filters hidden diagnostics from excluded scopes.
- `dotnet format` include/exclude folder paths need trailing separators; vendored code stays pristine.
- Stale instrumented binaries: compare publish time against the newest commit touching instrumented sources, not HEAD (docs-only commits cause false `stale_binaries: true`).
- `fuzz-all.ps1` calls the fuzz engine directly, so it does not produce `findings-for-agent.md` provenance headers; only `dev.ps1 fuzz` does.
- Line endings: `* text=auto eol=crlf`; install the hook once per clone.
