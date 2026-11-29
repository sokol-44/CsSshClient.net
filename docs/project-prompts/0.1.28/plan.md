# Implementation Plan: split dev.ps1 and document dev commands

Source spec: `docs/project-prompts/0.1.28-split-dev-commands-and-document.md`

## Overview
Dev-tooling-only refactor: replace the 704-line `tools/dev.ps1` with a thin dispatcher (target <= 150 lines) that dot-sources one command function per file under `tools/dev-lib/` plus `_common.ps1`; relocate all top-level `tools/*.ps1` there; add `docs/development/dev-commands.md` as the single source of truth for direct/`just` usage, switches and examples; derive `dev.ps1`/`just` help from that doc via marker-delimited sections. No product code, no new campaign runs.

## Architecture decisions
- `tools/dev.ps1`: keeps `param(...)`, StrictMode/$ErrorActionPreference, `$repoRoot`/`$toolsDir` + Push/Pop-Location, no-arg catalog (10 commands incl. `install-hooks`), generic/per-command help dispatch, and a thin `switch` calling functions loaded from `tools/dev-lib/<command>.ps1`. Additive `[switch]$Help` only; all existing parameter names/defaults unchanged.
- `tools/dev-lib/_common.ps1`: shared `Stamp`, `Sha256`, `Resolve-Tool`, `Write-Report`, `Invoke-PwshFile`, `Get-CommandHelp` (marker extraction from `docs/development/dev-commands.md`, fail-safe fallback).
- Command files: `tools/dev-lib/{build,fuzz,profile,bench,analyze,format,clean,test,install-hooks}.ps1`, one function each, dot-source `_common.ps1`; bodies moved verbatim.
- Filename collision resolution (spec §1 vs §2 overlap): command files keep `<command>.ps1`; relocated engine scripts that collide are named `fuzz-campaign.ps1`, `profile-capture.ps1`, `analyze-cli.ps1`. Non-colliding relocations keep their names (`fuzz-all.ps1`, `fuzz-repro.ps1`, `format-check.ps1`, `publish.ps1`, `audit.ps1`).
- Relocated scripts `$PSScriptRoot` is now `tools/dev-lib`: set `$toolsDir = Split-Path -Parent $PSScriptRoot`, `$repoRoot = Split-Path -Parent $toolsDir`; replace script-root-relative config/data paths with `$toolsDir`. No shims at old paths.
- Help sync: `<!-- help:start <key> -->` / `<!-- help:end <key> -->` markers in `dev-commands.md`; generic key `general`, one per command (incl. `linux-parity`). No hardcoded help text.
- Linux parity helper (user-added, 0.1.28): `tools/dev-lib/collect-linux-parity.ps1`, exposed as `dev.ps1 linux-parity` with default report `tools/.parity/runs/<stamp>-linux-parity.md` (gitignored); child pwsh keeps its `[CmdletBinding()]` probe logic isolated.
- `fuzz -Target all` and `fuzz-all.ps1` finish with a `--- fuzz reports ---` block of `REPORT <path>` lines; docs explain `-Seconds` / `max_total_time`, early crash exit and output locations, plus rough per-command timings.
- `tools/hooks/` and JSON configs (`fuzz-config.json`, `fuzz-targets.json`, `test-groups.json`) stay in `tools/`.
- Verification: dispatch/help/command smoke + `dotnet build`/`dotnet test` gates; no new fuzz/bench/profile campaigns (spec §5).

## Task list

### Phase 1: Foundation
- [x] T1: write version plan + task list (`docs/project-prompts/0.1.28/`).
- [x] T2: create `tools/dev-lib/_common.ps1` + nine command files; reduce `tools/dev.ps1` to thin dispatcher with catalog + docs-derived help.

### Checkpoint: Foundation
- [ ] No-arg help, `<cmd> help`, unknown-command fail-fast; `dev.ps1 <= 150` lines.

### Phase 2: Relocation
- [x] T3: move `fuzz*.ps1`, `profile.ps1`, `analyze.ps1`, `format-check.ps1`, `publish.ps1`, `audit.ps1` into `tools/dev-lib/`; fix root/config paths and all call sites (incl. generated replay commands).

### Checkpoint: Relocation
- [ ] All relocated scripts resolve `tools/` config/data from `$toolsDir`; no references to old paths remain in executable code.

### Phase 3: Documentation & help wiring
- [x] T4: author `docs/development/dev-commands.md` with help markers, Command line/Switches tables, explained examples for all commands, agent-output paths, exit codes, hard exclusions, gotchas.
- [x] T5: align `justfile` (`help` recipe, `install-hooks` recipe, doc comments) and per-command help routing.
- [x] T6: update cross-links (`docs/development/README.md`, `docs/usage.md`, `docs/README.md`, `docs/tools/README.md`, `README.md`, `AGENTS.md`, `docs/changelog.md`, `.serena/memories/*`); document fuzz time/completion semantics and rough timings.
- [x] T7: integrate user-added `Collect-LinuxBuildParityInfo.ps1` as `linux-parity` (rename to `tools/dev-lib/collect-linux-parity.ps1`, dev.ps1 command + `-OutputPath`, docs/help/just, gitignore); make `fuzz -Target all` / `fuzz-all.ps1` print a final `REPORT <path>` list.

### Checkpoint: Complete
- [x] T8: verification — `dotnet build LightSshClient.slnx -c Debug`, `dotnet test LightSshClient.slnx --no-build`, `just --list`, dispatch/help/clean-dry-run/linux-parity smoke; doc cross-links resolve.

## Risks and mitigations
| Risk | Impact | Mitigation |
|------|--------|------------|
| `$PSScriptRoot` shift after relocation breaks config/data lookup | High | Explicit `$toolsDir`/`$repoRoot` in every relocated script; smoke each path-dependent command |
| `fuzz.ps1`/`profile.ps1`/`analyze.ps1` name collision with command files | Med | Deterministic rename map documented in this plan + docs |
| Help extraction drift if markers missing | Med | Fail-safe generic catalog + doc pointer; markers are stable comments |
| Accidentally changing command stdout/exit codes | High | Move bodies verbatim; smoke tests on safe commands; no new campaigns |
| Hook/config paths broken by directory moves | Med | Keep `tools/hooks/` and JSON configs in place; update only call sites |

## Open questions
All spec open questions resolved by `For any open question do recommended action` and prior user choices: relocate all top-level scripts; `_common.ps1` + per-command files; docs-derived help; include `install-hooks`. Collision naming resolved by the decision above.
