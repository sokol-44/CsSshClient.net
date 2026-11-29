# Implementation Plan: 0.1.5 — Extended Fuzzing (SharpFuzz)

Source spec: `docs/project-prompts/0.1.5-add-more-fuzzing.md` (user prompt; generated files
here). Governing base specs (linked):
[00-architecture](../0.1.0/00-architecture-and-boundaries.md) ·
[06-testing](../0.1.0/06-testing-and-verification.md) ·
[07-versioning](../0.1.0/07-versioning-and-spec-schema.md).
Task list: `docs/prompt/0.1.5/todo.md`. Run report: `fuzz-report.md` (this dir).

## Overview

Coverage-guided fuzzing of THIS project's hostile-input surfaces with
SharpFuzz (https://github.com/metalnem/sharpfuzz). External libraries are
NOT fuzz targets (user constraint): SSH.NET, Avalonia, SkiaSharp, NStack
are never instrumented. Vendored XtermSharp (`Terminal/XtermEngine/`) IS
project code (we maintain it; 16 fixes in 0.1.1) → instrumented.

## Engine decision (recommended action)

**libFuzzer via `libfuzzer-dotnet-windows.exe`** (prebuilt release
v2025.05.02.0904, downloaded to `tools/.fuzz/`, gitignored). AFL needs
WSL+gcc; this machine's WSL Ubuntu has no dotnet. Native Windows libFuzzer
works with the installed .NET 10 SDK. SharpFuzz.CommandLine 2.2.0 installed
as a global dotnet tool (`sharpfuzz`).

## Instrumentation scoping (spec item 2: exclude external libraries)

Upstream `fuzz-libfuzzer.ps1` instruments EVERY non-System dll — unusable
here (would instrument SSH.NET/Avalonia). Our `tools/fuzz.ps1` instruments
ONLY the allowlist:
`LightSshClient.Core.dll`, `LightSshClient.Terminal.dll`,
`LightSshClient.Ssh.dll` (Ssh only for the agent target). The fuzz driver
assembly itself is excluded (upstream behavior).

## Targets (all parse hostile/untrusted input)

| Target | Surface | Expected exceptions (caught) |
| --- | --- | --- |
| `terminal` | `XtermSharp.Terminal.Feed` via fresh 80x24 bridge per input; cursor/scroll invariants asserted after | none (parser must never throw) |
| `cli` | `CommandLineParser.TryParse` over UTF-8 argv split on NUL | none (TryParse contract) |
| `json` | `JsonSessionStorage` load path over raw file bytes (temp file per input) | none (corrupt-file recovery contract, 0.1.0) |
| `agent` | `SshAgentClient.ListIdentities`/`Sign` reply parsing via scripted stream | `SshAgentException` only |

Driver: `tools/LightSshClient.Fuzz/` — ONE multi-target console exe
(`--target=<name>` passed via libfuzzer-dotnet `--target_arg`), NOT in
`LightSshClient.slnx` (keeps build/test gates unchanged; SharpFuzz package
reference confined to the fuzz tool). Each target also runs standalone:
`dotnet run -- --target=terminal <inputfile>` (SharpFuzz fallback mode) —
this is how crash artifacts are reproduced.

Seeds: `tools/fuzz-seeds/<target>/` minimal valid inputs + VT/OSC/DCS
snippets. Dictionary: `tools/fuzz.dict` (VT escapes, CSI finals, agent
message bytes). Findings: `tools/fuzz-findings/<target>/` (gitignored
except minimized reproducers added as regression tests).

## Scripts (spec item 2, dir `tools/`)

- `tools/fuzz.ps1 -Target <name> [-Seconds 60] [-MaxLen 65536]` — publish
  driver, instrument allowlist dlls, run libfuzzer-dotnet with corpus+dict,
  `-max_total_time`, `-timeout=10`, `-rss_limit_mb=2048`; artifacts to
  findings dir; exit code = libFuzzer exit code.
- `tools/fuzz-all.ps1 [-Seconds 60]` — all four targets sequentially,
  terse PASS/FAIL summary line per target.
- `tools/fuzz-repro.ps1 -Target <name> -Input <file>` — standalone replay
  of a finding (no instrumentation needed).

## Verification (user directive: run the tools)

Run `fuzz-all.ps1` with a real time budget (≥60 s/target), record exec
counts + findings in `fuzz-report.md`. Any crash: minimize, fix in project
code, add a regression test to the matching unit-test project, re-run.
Full unit suite + rig suite re-run as regression gates.

## Task list

1. T1 Fuzz driver project + 4 targets + seeds/dict (standalone smoke).
2. T2 Scripts (fuzz.ps1/fuzz-all.ps1/fuzz-repro.ps1) + .gitignore + tool bootstrap docs.
3. T3 RUN the campaigns; triage findings; fixes + regression tests; report.
4. T4 Release wrap-up: version 0.1.5, README/AGENTS/usage/docs index,
   memories, Release gates, commit, tag v0.1.5.

## Risks

| Risk | Mitigation |
| --- | --- |
| libFuzzer false positives from OOM/hang in driver | per-input fresh state, rss limit, timeout flag; repro script confirms |
| Instrumentation breaks Avalonia types in Terminal.dll | KeyMapper not a target; terminal target only touches XtermSharp+Bridge; instrument whole Terminal.dll but driver never loads Avalonia assemblies |
| Findings dir pollution | gitignored; only minimized reproducers committed as tests |
| SharpFuzz tool version drift | pinned 2.2.0 + libfuzzer-dotnet release tag recorded in report |

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.