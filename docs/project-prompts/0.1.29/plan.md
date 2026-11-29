# Implementation Plan: dev help docs, friendly errors and Linux guide

Source spec: `docs/project-prompts/0.1.29-dev-help-errors-and-linux-guide.md`

## Overview
Dev-tooling/docs-only increment. Replace marker-delimited help in `docs/development/dev-commands.md` with heading-based section extraction rendered by PowerShell `Show-Markdown` (TTY only, plain-text fallback), align `just` recipes with `dev.ps1` (identical help forms + passthrough), add a no-exception validation/conflict layer and `-List` enumerations, extend `test` with result display/save, fix `clean -List`/`-Apply` defects, expand `linux-parity`, and author `docs/development/dev-linux.md`. No product code, no new campaigns.

## Architecture decisions
- Help single source stays `docs/development/dev-commands.md`; `<!-- help:start/end -->` markers removed. `Get-CommandHelp` in `_common.ps1` extracts `general` = doc intro + `## Command line` (through `## Switches`), command keys = `### <key>` inside `## Examples` until next `### `/`## `/EOF. `### dev.ps1`/`### via just` subsections live before `## Examples`, so no key collision.
- Rendering helper `Show-RenderedText -Text [-NoRender]` in `_common.ps1`: `Show-Markdown -InputObject` only on interactive stdout, plain text when `[Console]::IsOutputRedirected` or `-NoRender`, with try/catch fallback (no VT100 escapes into logs/agents). Fail-safe terse catalog retained when the doc is missing.
- `dev.ps1` keeps param names/defaults (additive `-SaveTo`, `-ListGroups`, `-NoRender`); `[ValidateSet]` removed from `-Mode`/`-AnalyzeMode` so all bad values flow through one friendly validator. Top-level `catch` converts any `throw` into `ERROR <msg>` + help hint on stderr, exit 2; no `Exception:`/stack trace.
- Data-driven validation in `_common.ps1`: per-command allowed switch sets + conflict matrix (clean `List`↔`Apply`/`DeleteRun`, `DeleteRun`↔`OlderThanDays`; test `ListGroups`↔run selectors, `All`↔`Group`/`Test`, `Group`↔`Test`; query-only `List` vs action switches). Checked via `$PSBoundParameters` before dispatch.
- Enumerations are read-only and side-effect free: `fuzz`/`profile`/`analyze`/`build`/`test` `-List`, bare `dev.ps1 -List` catalog; sources `tools/fuzz-targets.json`, `tools/fuzz-config.json`, `tools/test-groups.json`, and explicit mode/config lists in docs.
- `clean`: empty target + `-List` = all targets; target restricts listing; age from stamp in name (`yyyyMMdd-HHmmss`) with `LastWriteTime` fallback; `-DeleteRun` and `-OlderThanDays` mutually exclusive; 0 candidates prints `NONE ...`; `DELETED <path>` always printed; HARD EXCLUSIONS unchanged.
- `test`: `-ListGroups` bypasses build; `-SaveTo`/`-OutputPath` writes consolidated raw output + markdown summary; plain `PASS/FAIL group=...` lines always; markdown summary via `Show-RenderedText`. `-Group`+`-Test` and `-All`+selectors rejected as conflicts.
- `justfile`: optional trailing `help=""` param per recipe branching to `<cmd> help`; `help` recipe takes optional command; `command-help` retained; `dev <command> *args` passthrough; doc comments name value ranges and point to `docs/development/dev-commands.md`. All three help forms produce identical text.
- `linux-parity`: widened env scan (proxy values redacted, `SSH_AUTH_SOCK` never emitted verbatim), tool/RID/test-group/fuzz-target availability, Debian+Fedora root/user checklist; consumed by new `docs/development/dev-linux.md`.
- Verification: help/error/list/clean/test-save/parity smoke + `just --list`; `dotnet build LightSshClient.slnx -c Debug` 0 warnings; `dotnet test LightSshClient.slnx --no-build` green. One commit per `Tx`.

## Task list

### Phase 1: Help foundation
- [ ] T1: write version plan + task list (`docs/project-prompts/0.1.29/`).
- [ ] T2: restructure `dev-commands.md` (no markers, `### dev.ps1`/`### via just`, full Switches + conflicts, commented examples) and rewrite help extraction/rendering in `_common.ps1`.

### Checkpoint: Help foundation
- [ ] No marker strings remain; no-arg/`-Help`/`<cmd> help` identical; redirected output has no VT100 escapes.

### Phase 2: Tooling
- [ ] T3: friendly error/validation layer (unknown command, allowed switches, conflict matrix, top-level catch, exit 2).
- [ ] T4: enumeration options (`fuzz -List`, `analyze -List`, `profile -List`, `build -List`, `test -ListGroups`, bare `-List`).
- [ ] T5: `test` results display/save (`-SaveTo`/`-OutputPath`, `-NoRender`, `-ListGroups` wiring).
- [ ] T6: fix `clean` target/days/list/apply/delete-run behavior + docs.

### Checkpoint: Tooling
- [ ] Error/list/clean smoke pass with no exceptions; hard exclusions intact.

### Phase 3: Wrapper, Linux guide, wrap-up
- [ ] T7: `just` help parity, passthrough, improved descriptions and new recipes.
- [ ] T8: expand `linux-parity`, author `docs/development/dev-linux.md`, update cross-links/changelog/memory.
- [ ] T9: final verification (help/error/list/clean/test-save/parity smoke, build, tests, `just --list`).

### Checkpoint: Complete
- [ ] All acceptance criteria in spec §9 met; ready for review.

## Risks and mitigations
| Risk | Impact | Mitigation |
|------|--------|------------|
| Help extraction keys collide with `### dev.ps1`/`### via just` | Med | Restrict command-key scan to `## Examples`; general = pre-`## Switches` prefix |
| `Show-Markdown` emits VT100 into redirected output | High | TTY-only guard + `-NoRender` + try/catch plain fallback; verify with redirected smoke |
| Validation rejects valid existing calls (e.g. `just clean days=7`) | Med | Update `justfile` to pass explicit target; smoke every recipe and documented example |
| Removing `[ValidateSet]` changes binding behavior | Med | Explicit allowed-value checks with friendly errors; smoke invalid `-Mode`/`-AnalyzeMode` |
| `clean` stamp vs `LastWriteTime` mismatch explains `candidates=0` | Med | Stamp-first age parsing with `LastWriteTime` fallback; explicit `NONE` diagnostic |
| CRLF drift from new files | Low | `.gitattributes` + hook normalization; `git diff --check` before commit |

## Open questions
All spec open questions resolved by approved decisions: both `just <cmd> help` and `just help <cmd>` match `just command-help <cmd>`; test results extend `test` (no new command); TTY-only rendering; `clean -List -OlderThanDays N` honors the cutoff. Remaining non-goals (native PerfView on Linux, system-wide shell change, secret capture) are recorded in spec §8.
