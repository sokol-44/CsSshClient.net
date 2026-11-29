set shell := ["pwsh", "-NoLogo", "-NoProfile", "-Command"]

dev := "tools/dev.ps1"

# Show available recipes (same catalog as tools/dev.ps1).
default:
    pwsh -NoProfile -File {{dev}} 2>&1 | Out-Host

# Show dev.ps1 command help.
help:
    pwsh -NoProfile -File {{dev}} 2>&1 | Out-Host

# Show help for one command (e.g. just command-help build).
command-help command:
    pwsh -NoProfile -File {{dev}} {{command}} help

# Build self-contained release dirs (Debug|Release|Both).
build config="Debug" rid="win-x64":
    pwsh -NoProfile -File {{dev}} build -Config {{config}} -Rid {{rid}}

# Build both Debug and Release self-contained dirs.
build-release:
    pwsh -NoProfile -File {{dev}} build -Config Both -Rid win-x64

# Run a fuzz campaign.
fuzz target="terminal" seconds="60" maxlen="65536":
    pwsh -NoProfile -File {{dev}} fuzz -Target {{target}} -Seconds {{seconds}} -MaxLen {{maxlen}}

# Capture profiling data from a running process.
profile mode="all" seconds="20" pid="0":
    pwsh -NoProfile -File {{dev}} profile -Mode {{mode}} -Seconds {{seconds}} -ProcessId {{pid}}

# Run BenchmarkDotNet campaign.
bench filter="*":
    pwsh -NoProfile -File {{dev}} bench -Filter {{filter}}

# Run Roslynator analysis (Triage|Gate).
analyze mode="Gate":
    pwsh -NoProfile -File {{dev}} analyze -AnalyzeMode {{mode}}

# Verify formatting (check only).
format:
    pwsh -NoProfile -File {{dev}} format

# Dry-run clean old artifacts.
clean days="7":
    pwsh -NoProfile -File {{dev}} clean -OlderThanDays {{days}}

# Apply clean.
clean-apply days="7":
    pwsh -NoProfile -File {{dev}} clean -OlderThanDays {{days}} -Apply

# Run all tests.
test:
    pwsh -NoProfile -File {{dev}} test -All

# Run a logical test group.
test-group group:
    pwsh -NoProfile -File {{dev}} test -Group {{group}}

# Run tests matching a FullyQualifiedName substring.
test-one name:
    pwsh -NoProfile -File {{dev}} test -Test {{name}}

# Install the LF->CRLF pre-commit hook (tools/hooks).
install-hooks:
    pwsh -NoProfile -File {{dev}} install-hooks

# Collect Windows host state and generate a Debian 13 setup checklist.
linux-parity:
    pwsh -NoProfile -File {{dev}} linux-parity

alias b := build
alias t := test
alias f := fuzz
