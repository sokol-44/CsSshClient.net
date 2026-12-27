set shell := ["pwsh", "-NoLogo", "-NoProfile", "-Command"]

dev := "tools/dev.ps1"

# Show available recipes (same catalog as tools/dev.ps1); full switches: docs/development/dev-commands.md.
default:
    pwsh -NoProfile -File {{dev}} 2>&1 | Out-Host

# Show general help; append a command for its help, e.g. just help fuzz (full docs: docs/development/dev-commands.md).
help command="":
    pwsh -NoProfile -File {{dev}} {{command}} help

# Show help for one command, e.g. just command-help build; identical to just build help (docs/development/dev-commands.md).
command-help command:
    pwsh -NoProfile -File {{dev}} {{command}} help

# Raw passthrough to dev.ps1: just dev <command> [-Switch value ...]; see docs/development/dev-commands.md.
dev *args:
    pwsh -NoProfile -File {{dev}} {{args}}

# Build release dirs: dev.ps1 build -Config Debug|Release|Both -Rid <RID>. Append 'help' for full switches.
build *args:
    pwsh -NoProfile -File {{dev}} build {{ if args == "help" { "help" } else { args } }}

# Build both Debug and Release self-contained dirs for win-x64; append 'help' for build switches.
build-release *args:
    pwsh -NoProfile -File {{dev}} build {{ if args == "help" { "help" } else { "-Config Both -Rid win-x64" } }}

# List build configs (Debug|Release|Both) and the default RID; no publish runs.
build-list *args:
    pwsh -NoProfile -File {{dev}} build {{ if args == "help" { "help" } else { "-List" } }}

# Fuzz campaign: dev.ps1 fuzz -Target cli|json|agent|sshconfig|forwardspec|proxyjump|all -Seconds N -MaxLen N; engine is platform-selected (wine fallback). Append 'help'.
fuzz *args:
    pwsh -NoProfile -File {{dev}} fuzz {{ if args == "help" { "help" } else { args } }}

# List fuzz targets with seeds/corpus/description from tools/fuzz-targets.json; no campaign runs.
fuzz-list *args:
    pwsh -NoProfile -File {{dev}} fuzz {{ if args == "help" { "help" } else { "-List" } }}

# Replay all five committed fuzz seeds (dev.ps1 fuzz-repro -All); append 'help' for switches.
fuzz-repro-all *args:
    pwsh -NoProfile -File {{dev}} fuzz-repro {{ if args == "help" { "help" } else { "-All" } }}

# List the five fuzz-repro seeds without building; append 'help' for switches.
fuzz-repro-list *args:
    pwsh -NoProfile -File {{dev}} fuzz-repro {{ if args == "help" { "help" } else { "-List" } }}

# Capture profile: dev.ps1 profile -Mode trace|counters|gcdump|dump|all -ProcessId N -Seconds N. Append 'help'.
profile *args:
    pwsh -NoProfile -File {{dev}} profile {{ if args == "help" { "help" } else { args } }}

# List profile modes (-Mode) with caveats; no capture runs.
profile-list *args:
    pwsh -NoProfile -File {{dev}} profile {{ if args == "help" { "help" } else { "-List" } }}

# Benchmark campaign: dev.ps1 bench -Filter '*BDN filter*' -Project <csproj>. Append 'help' for switches.
bench *args:
    pwsh -NoProfile -File {{dev}} bench {{ if args == "help" { "help" } else { args } }}

# Roslynator gate/triage: dev.ps1 analyze -AnalyzeMode Gate|Triage -Projects 'A,B'. Append 'help'.
analyze *args:
    pwsh -NoProfile -File {{dev}} analyze {{ if args == "help" { "help" } else { args } }}

# List analyze modes (Gate|Triage) and exit-code semantics; no build or analysis runs.
analyze-list *args:
    pwsh -NoProfile -File {{dev}} analyze {{ if args == "help" { "help" } else { "-List" } }}

# Manual-only live LAN rig probe (dev.ps1 rig); append 'help' for switches.
rig *args:
    pwsh -NoProfile -File {{dev}} rig {{ if args == "help" { "help" } else { args } }}

# List all 39 rig scenarios, endpoint and auth knobs without connecting.
rig-list *args:
    pwsh -NoProfile -File {{dev}} rig {{ if args == "help" { "help" } else { "-List" } }}

# xterm conformance report, ANSI stripped (dev.ps1 conformance); append 'help' for switches.
conformance *args:
    pwsh -NoProfile -File {{dev}} conformance {{ if args == "help" { "help" } else { args } }}

# List conformance fixtures/baseline without running the suite; append 'help'.
conformance-list *args:
    pwsh -NoProfile -File {{dev}} conformance {{ if args == "help" { "help" } else { "-List" } }}

# PSScriptAnalyzer gate with justified suppressions (dev.ps1 lint); append 'help' for switches.
lint *args:
    pwsh -NoProfile -File {{dev}} lint {{ if args == "help" { "help" } else { args } }}

# Read-only lint rules/suppressions catalog; append 'help' for switches.
lint-list *args:
    pwsh -NoProfile -File {{dev}} lint {{ if args == "help" { "help" } else { "-List" } }}

# Read-only cross-platform agent environment snapshot (dev.ps1 agent-env); append 'help'.
agent-env *args:
    pwsh -NoProfile -File {{dev}} agent-env {{ if args == "help" { "help" } else { args } }}

# Dependency vulnerability audit with agent report (dev.ps1 audit); append 'help' for switches.
audit *args:
    pwsh -NoProfile -File {{dev}} audit {{ if args == "help" { "help" } else { args } }}

# Read-only audit catalog: command, default report dir, exit semantics.
audit-list *args:
    pwsh -NoProfile -File {{dev}} audit {{ if args == "help" { "help" } else { "-List" } }}

# Verify formatting only (dotnet format --verify-no-changes); append 'help' for switches.
format *args:
    pwsh -NoProfile -File {{dev}} format {{ if args == "help" { "help" } else { "" } }}

# Clean dry-run: with no args lists all dated runs; else pass clean args (target, -OlderThanDays N, -Apply). Append 'help'.
clean *args:
    pwsh -NoProfile -File {{dev}} clean {{ if args == "" { "-List" } else { if args == "help" { "help" } else { args } } }}

# Apply clean to all targets with a 7-day cutoff; pass a target/flags to restrict, e.g. just clean-apply fuzz -OlderThanDays 1.
clean-apply *args:
    pwsh -NoProfile -File {{dev}} clean {{ if args == "help" { "help" } else { if args == "" { "all -Apply" } else { args + " -Apply" } } }}

# List dated run artifacts: no args = all targets, or pass a target and -OlderThanDays N. Append 'help'.
clean-list *args:
    pwsh -NoProfile -File {{dev}} clean {{ if args == "help" { "help" } else { args + " -List" } }}

# Run all tests (-All) by default; pass test switches instead, e.g. just test -Group core. Append 'help'.
test *args:
    pwsh -NoProfile -File {{dev}} test {{ if args == "" { "-All" } else { if args == "help" { "help" } else { args } } }}

# Run one test group from tools/test-groups.json: just test-group terminal-parser; append 'help'.
test-group *args:
    pwsh -NoProfile -File {{dev}} test {{ if args == "help" { "help" } else { "-Group " + args } }}

# Run tests matching a FullyQualifiedName substring: just test-one KeyMapper; append 'help'.
test-one *args:
    pwsh -NoProfile -File {{dev}} test {{ if args == "help" { "help" } else { "-Test " + args } }}

# List test groups from tools/test-groups.json (15 groups); no build or tests run.
test-groups *args:
    pwsh -NoProfile -File {{dev}} test {{ if args == "help" { "help" } else { "-ListGroups" } }}

# Run the full suite and save raw output + summary: just test-save <path>; append 'help'.
test-save *args:
    pwsh -NoProfile -File {{dev}} test {{ if args == "help" { "help" } else { "-All -SaveTo " + args } }}

# Install the LF->CRLF pre-commit hook from tools/hooks; append 'help' for details.
install-hooks *args:
    pwsh -NoProfile -File {{dev}} install-hooks {{ if args == "help" { "help" } else { "" } }}

# Collect Windows host state and write a Debian 13/Fedora dev-env checklist (tools/.parity/runs/).
linux-parity *args:
    pwsh -NoProfile -File {{dev}} linux-parity {{ if args == "help" { "help" } else { "" } }}

# Native crash dump helper: dev.ps1 dump-capture [-DumpDir p] [-DryRun] [-ApplyWer|-RemoveWer]. Append 'help'.
dump-capture *args:
    pwsh -NoProfile -File {{dev}} dump-capture {{ if args == "help" { "help" } else { args } }}

# Local quality gate meta-command (dev.ps1 check); append 'help' for switches.
check *args:
    pwsh -NoProfile -File {{dev}} check {{ if args == "help" { "help" } else { args } }}

# Report-only lizard/jscpd hotspot and duplication scan (dev.ps1 quality-report); append 'help'.
quality-report *args:
    pwsh -NoProfile -File {{dev}} quality-report {{ if args == "help" { "help" } else { args } }}

# Run Desktop glyph harness smoke tests (dev.ps1 glyph-audit); append 'help' for switches.
glyph-audit *args:
    pwsh -NoProfile -File {{dev}} glyph-audit {{ if args == "help" { "help" } else { args } }}

# Audit TRX skips vs tools/skip-allowlist.json: just check-skipped-tests -- -TrxPath <path.trx>.
check-skipped-tests *args:
    pwsh -NoProfile -File {{dev}} check-skipped-tests {{ if args == "help" { "help" } else { args } }}

alias b := build
alias t := test
alias f := fuzz
