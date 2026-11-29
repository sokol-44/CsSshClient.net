# Task list — 0.1.29 dev help docs, friendly errors and Linux guide

Source: `docs/project-prompts/0.1.29-dev-help-errors-and-linux-guide.md` (group count corrected 13 → 15 per `tools/test-groups.json`, user-approved 2026-11-27).
Plan: `docs/project-prompts/0.1.29/plan.md`. Commit per task on completion.
Status: T1–T9 complete (2026-11-27). Verification: `dotnet build LightSshClient.slnx -c Debug` 0 warnings / 0 errors; `dotnet test LightSshClient.slnx --no-build` 644 green (Core 87 / Ssh 105 / Terminal 373 / Desktop 79); help forms identical (direct/`just`) with no VT100 escapes; error smoke exit 2 / `ERROR` / no `Exception:`; `-List` catalogs read-only; clean list/dry-run/apply smoke; parity report sections present; `just --list` 25 recipes; 22 PowerShell files parse clean.

## T1: Write version plan + task list
**Acceptance:** `docs/project-prompts/0.1.29/{plan,todo}.md` exist; decisions, risks, ordered tasks, checkpoints recorded.
**Verification:** files reread; no pre-existing plan overwritten.
**Dependencies:** none.
**Files:** `docs/project-prompts/0.1.29/plan.md`, `docs/project-prompts/0.1.29/todo.md`.
**Scope:** S.

## T2: Help docs restructure + Show-Markdown rendering
**Acceptance:**
- [x] All `<!-- help:start/end ... -->` markers removed from `docs/development/dev-commands.md`; `## Command line` split into `### dev.ps1 (direct)` and `### via just`; command table header `Switches` with conflicts column; full Switches table (incl. new `-SaveTo`, `-ListGroups`, `-NoRender`) with conflict/constraint column; 1-2 line commented examples in every tool section.
- [x] `Get-CommandHelp` in `tools/dev-lib/_common.ps1` extracts `general` (intro + Command line) and `### <key>` sections inside `## Examples`; new `Show-RenderedText` uses `Show-Markdown` only on interactive stdout, plain fallback on redirect/`-NoRender`, never throws.
- [x] No-arg, `-Help`, `<cmd> help` produce identical text; doc-missing fallback intact.
**Verification:** `dev.ps1`, `dev.ps1 -Help`, `dev.ps1 fuzz help`, `dev.ps1 build help`; grep zero markers; redirected output has no ESC byte.
**Dependencies:** T1.
**Files:** `docs/development/dev-commands.md`, `tools/dev-lib/_common.ps1`, `tools/dev.ps1`.
**Scope:** M.

## T3: Friendly errors + validation
**Acceptance:**
- [x] Unknown command, unknown/disallowed switch for a command, invalid allowed values (`-Mode`, `-AnalyzeMode`, config, target, group) and conflict pairs print `ERROR ...` + help hint on stderr, exit 2, no `Exception:`/stack trace; top-level catch converts throws.
- [x] Conflict matrix documented in Switches/examples tables (clean, test, query-only `-List`).
**Verification:** smoke `bogus`, invalid `-Mode`, `clean -Apply` without target, each documented conflict; capture stderr for `Exception:`.
**Dependencies:** T2.
**Files:** `tools/dev.ps1`, `tools/dev-lib/_common.ps1`, `docs/development/dev-commands.md`.
**Scope:** M.

## T4: Enumeration options
**Acceptance:**
- [x] `fuzz -List`, `analyze -List`, `profile -List`, `build -List`, `test -ListGroups` (and test `-List`), bare `dev.ps1 -List` print catalogs from JSON/ValidateSet-equivalent lists, exit 0, no build/campaign/run side effects.
- [x] Unknown selector (e.g. `fuzz -List -Target bogus`) friendly error; docs list enumeration commands.
**Verification:** run each `-List` twice (no artifacts created); cross-check counts against `tools/fuzz-targets.json` / `tools/test-groups.json`.
**Dependencies:** T3.
**Files:** `tools/dev.ps1`, `tools/dev-lib/{fuzz,analyze,profile,build,test,_common}.ps1`, `docs/development/dev-commands.md`.
**Scope:** M.

## T5: Test results display/save
**Acceptance:**
- [x] `test` supports `-SaveTo`/`-OutputPath` (consolidated raw output + markdown summary), `-NoRender` (plain summary always), `-ListGroups` (no build); plain `PASS/FAIL group=...` lines + aggregate preserved; TTY renders markdown summary.
- [x] `-Group`+`-Test` and `-All`+selectors rejected with documented reason.
**Verification:** `test -ListGroups` shows 15 groups; `test -Test <one> -SaveTo <temp>` writes file and exits 0; redirected run has no ESC bytes.
**Dependencies:** T4.
**Files:** `tools/dev.ps1`, `tools/dev-lib/test.ps1`, `docs/development/dev-commands.md`.
**Scope:** M.

## T6: Fix clean list/apply/delete-run
**Acceptance:**
- [x] `clean -List` lists all targets; `clean fuzz -List` lists fuzz only; `-OlderThanDays N` honored in list (default 7); age from run stamp with `LastWriteTime` fallback; `-DeleteRun`+`-OlderThanDays` conflict; `-List`+`-Apply` conflict.
- [x] `-Apply` prints every `DELETED <path>`; 0 candidates prints explicit `NONE ...`; HARD EXCLUSIONS unchanged.
**Verification:** dry-run smoke on real `tools/.{fuzz,profile,bench,analysis}` dirs; no deletions outside explicit `-Apply`; grep exclusion list unchanged.
**Dependencies:** T3.
**Files:** `tools/dev-lib/clean.ps1`, `docs/development/dev-commands.md`.
**Scope:** M.

## T7: just parity/help
**Acceptance:**
- [x] `just <cmd> help`, `just help <cmd>`, `just command-help <cmd>` print identical text; `help` accepts optional command; recipes accept optional trailing `help=""`.
- [x] `just dev <command> *args` passthrough; aliases `b`/`t`/`f` kept; new recipes for list/save options; doc comments state value ranges and point to `docs/development/dev-commands.md`; no broken recipe.
**Verification:** compare three help outputs via hash; `just --list`; smoke `just dev --help`/`just dev clean -List`.
**Dependencies:** T5, T6.
**Files:** `justfile`, `docs/development/dev-commands.md`.
**Scope:** M.

## T8: linux-parity + dev-linux guide
**Acceptance:**
- [x] `collect-linux-parity.ps1` scans widened env set (proxies redacted, `SSH_AUTH_SOCK` omitted), tool availability (pwsh/just/bun/pandoc/dotnet-* /cargo), RIDs, test groups, fuzz targets; Debian + Fedora root/user checklist.
- [x] New `docs/development/dev-linux.md` covers Debian 13 + Fedora prerequisites, .NET 10 SDK, PowerShell 7 install/config, just, PATH/env, build/test/fuzz, PerfView alternatives, WSL config, Fedora tips, parity-report consumption; cross-linked from dev-commands.md, development/README.md, docs/README.md, changelog.
**Verification:** `dev.ps1 linux-parity` report contains new sections; grep no raw proxy credentials or `SSH_AUTH_SOCK=<value>`; doc links resolve.
**Dependencies:** T2, T6.
**Files:** `tools/dev-lib/collect-linux-parity.ps1`, `docs/development/dev-linux.md`, `docs/development/{README,dev-commands}.md`, `docs/README.md`, `docs/changelog.md`, `AGENTS.md` (if needed), memory.
**Scope:** L.

## T9: Verification and wrap-up
**Acceptance:** spec §9 all green: identical help forms, error smoke without exceptions, clean list/apply semantics, enumerations, test groups/save, parity content, build 0 warnings, full suite green, `just --list` improved.
**Verification:** `dotnet build LightSshClient.slnx -c Debug`; `dotnet test LightSshClient.slnx --no-build`; help/error/list/clean/test-save/parity smoke; `just --list`; `git diff --check`.
**Dependencies:** T8.
**Files:** none (verification).
**Scope:** S.

## Checkpoint: Help foundation (after T2)
- [x] Marker-free doc, heading extraction, TTY-only rendering.

## Checkpoint: Tooling (after T6)
- [x] Friendly errors, enumerations, test-save, clean fixes verified; hard exclusions intact.

## Checkpoint: Complete (after T9)
- [x] All acceptance criteria met; ready for review.
