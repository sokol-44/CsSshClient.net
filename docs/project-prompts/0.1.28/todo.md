# Task list — 0.1.28 split dev.ps1 and document dev commands

Source: `docs/project-prompts/0.1.28-split-dev-commands-and-document.md`.
Plan: `docs/project-prompts/0.1.28/plan.md`. Commit per task on completion.
Status: T1–T8 complete (2026-11-27). Verification: `dotnet build` 0 warnings;
`dotnet test` 644 green (Core 87 / Ssh 105 / Terminal 373 / Desktop 79);
`just --list` 17 recipes; dev.ps1 78 lines, 11 help markers; no stale call paths.

## T1: Write version plan + task list
**Acceptance:** `docs/project-prompts/0.1.28/{plan,todo}.md` exist; decisions, risks, ordered tasks, checkpoints recorded.
**Verification:** files reread; no pre-existing plan overwritten.
**Dependencies:** none.
**Files:** `docs/project-prompts/0.1.28/plan.md`, `docs/project-prompts/0.1.28/todo.md`.
**Scope:** S.

## T2: Thin dispatcher + command files
**Acceptance:**
- [ ] `tools/dev.ps1` <= 150 lines; param names/defaults unchanged (additive `-Help` only); no-arg catalog lists `build fuzz profile bench analyze format clean test install-hooks` + doc pointer.
- [ ] `tools/dev-lib/_common.ps1` holds shared helpers + marker-based help extractor with fallback; nine `<command>.ps1` files each expose one function, dot-source `_common.ps1`.
- [ ] `<cmd> help` prints synopsis/switches/examples from docs (exit 0); `help` as first arg and `-Help` behave like no-arg; unknown command fails fast; bodies byte-equivalent (modulo file paths).
**Verification:** `pwsh -NoProfile -File tools/dev.ps1`, `<cmd> help`, bogus command; line count; `dotnet build LightSshClient.slnx -c Debug`.
**Dependencies:** T1.
**Files:** `tools/dev.ps1`, `tools/dev-lib/_common.ps1`, `tools/dev-lib/{build,fuzz,profile,bench,analyze,format,clean,test,install-hooks}.ps1`.
**Scope:** L (single cohesive subsystem).

## T3: Relocate standalone tool scripts
**Acceptance:**
- [ ] `fuzz.ps1 -> fuzz-campaign.ps1`, `profile.ps1 -> profile-capture.ps1`, `analyze.ps1 -> analyze-cli.ps1`; `fuzz-all.ps1`, `fuzz-repro.ps1`, `format-check.ps1`, `publish.ps1`, `audit.ps1` keep names; all under `tools/dev-lib/`; no duplicates at old paths.
- [ ] All relocated scripts resolve `tools/` config/data via `$toolsDir` and repo root via its parent; `Invoke-PwshFile` paths, `fuzz-all.ps1` callee, generated replay lines updated.
- [ ] `tools/hooks/` and JSON configs unchanged.
**Verification:** grep no stale `tools/fuzz.ps1` / `tools/profile.ps1` / `tools/analyze.ps1` call paths; path-resolution smoke for each script's non-campaign early exit.
**Dependencies:** T2.
**Files:** `tools/dev-lib/*.ps1`, `tools/dev.ps1`.
**Scope:** L (single cohesive relocation).

## T4: Author dev-commands documentation
**Acceptance:**
- [ ] `docs/development/dev-commands.md`: direct + `just` invocation, Command line/Switches tables (param/default/allowed/description), explained Examples for `build fuzz profile bench analyze format clean test install-hooks`, agent-facing outputs, exit codes, HARD EXCLUSIONS, gotchas.
- [ ] `<!-- help:start general -->` + one marker pair per command; extracted help matches doc content.
**Verification:** `dev.ps1 <cmd> help` output equals marked section; link check.
**Dependencies:** T2 (help contract), T3 (paths).
**Files:** `docs/development/dev-commands.md`.
**Scope:** M.

## T5: Align justfile
**Acceptance:** doc comments on all recipes; `help` recipe forwards to no-arg `dev.ps1`; `install-hooks` recipe added; aliases preserved; no duplicated help text.
**Verification:** `just --list` shows all recipes; `just help` output matches direct no-arg.
**Dependencies:** T4.
**Files:** `justfile`.
**Scope:** S.

## T6: Update cross-references and project memory
**Acceptance:** paths/links updated in `docs/development/README.md`, `docs/usage.md`, `docs/README.md`, `docs/tools/README.md`, `README.md`, `AGENTS.md`, `docs/changelog.md` (0.1.28 entry), `.serena/memories/*`; replay-line example updated in generated docs where present.
**Verification:** grep for old top-level script paths; docs links resolve.
**Dependencies:** T3, T4, T5.
**Files:** docs + memory files listed above.
**Scope:** M.

## T7: Integrate Linux parity helper + fuzz report paths
**Acceptance:**
- [ ] `tools/Collect-LinuxBuildParityInfo.ps1` moved/renamed to `tools/dev-lib/collect-linux-parity.ps1` (repo-root default, 0.1.28 header); exposed as `dev.ps1 linux-parity [-OutputPath <path>]` via a new command module; default report `tools/.parity/runs/<stamp>-linux-parity.md` gitignored.
- [ ] `dev.ps1 fuzz -Target all` and `tools/dev-lib/fuzz-all.ps1` end with `--- fuzz reports ---` / `REPORT <path>` lines; docs cover fuzz time/completion and rough timings.
- [ ] Spec/plan/todo/docs/just/changelog/AGENTS/memories updated for the 11th command.
**Verification:** `dev.ps1 linux-parity` smoke (report printed); `<cmd> help` for linux-parity; `just --list` shows `linux-parity`; parse check all dev-lib ps1.
**Dependencies:** T6.
**Files:** `tools/dev.ps1`, `tools/dev-lib/{collect-linux-parity,linux-parity,fuzz,fuzz-all}.ps1`, `.gitignore`, `justfile`, docs + spec/plan/todo.
**Scope:** M.

## T8: Verification and wrap-up
**Acceptance:** build 0 warnings; full test suite green; `just --list` works; no-arg/help/unknown-command/clean dry-run/linux-parity smoke pass; HARD-EXCLUSION integrity unchanged; no new campaign artifacts.
**Verification:** `dotnet build LightSshClient.slnx -c Debug`; `dotnet test LightSshClient.slnx --no-build`; `just --list`; smoke commands.
**Dependencies:** T7.
**Files:** none (verification).
**Scope:** S.

## Checkpoint: Foundation (after T2)
- [ ] Dispatcher thin, help/catalog correct, build clean.

## Checkpoint: Relocation (after T3)
- [ ] Scripts resolve data/config from new location; no stale call paths.

## Checkpoint: Complete (after T8)
- [ ] All acceptance criteria met; ready for review.
