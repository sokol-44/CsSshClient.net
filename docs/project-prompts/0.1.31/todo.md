# Task list — 0.1.31 Linux toolchain + fuzz engine

Source: `docs/project-prompts/0.1.31-linux-toolchain-and-fuzz-engine.md`. Plan: `docs/project-prompts/0.1.31/plan.md`. Commit per task on completion. Status: prep done; T1–T5 pending. Verification results appended at completion.

## Prep: spec, plan, task list
**Acceptance:** spec file saved by user; `plan.md` + this file exist; decisions, risks, ordered tasks and checkpoints recorded.
**Verification:** files reread; no pre-existing 0.1.31 plan overwritten.
**Dependencies:** none.
**Files:** `docs/project-prompts/0.1.31-linux-toolchain-and-fuzz-engine.md`, `docs/project-prompts/0.1.31/{plan,todo}.md`.
**Scope:** S.

## T1: Platform-select libFuzzer engine
**Acceptance:**
- [ ] `tools/fuzz-config.json`: `engine.exe` replaced by `engine.platforms` map (`windows.exe=libfuzzer-dotnet-windows.exe`, `linux.exe=libfuzzer-dotnet-debian`), same pinned release `v2025.05.02.0904`.
- [ ] `tools/dev-lib/fuzz-campaign.ps1`: resolves engine by `RuntimeInformation.IsOSPlatform`, downloads the selected asset, logs resolved engine, sets executable bit on Linux, explicit error on missing engine/launch failure. No CLI switch change.
**Verification:** `dev.ps1 fuzz -List`; short local campaign; malformed config → friendly ERROR; `git diff --check`.
**Dependencies:** prep.
**Files:** `tools/fuzz-config.json`, `tools/dev-lib/fuzz-campaign.ps1`.
**Scope:** M.

## T2: Dynamic wine detection and fallback
**Acceptance:**
- [ ] `tools/dev-lib/_common.ps1`: `Test-WineAvailable` = `Get-Command wine` + `wine --version` matches `^wine-\d`, cached per process; no hardcoded path.
- [ ] `fuzz-campaign.ps1`: falls back to Windows engine via wine only when Linux asset missing/unavailable and wine detected; otherwise explicit unsupported-on-Linux notice.
- [ ] `profile.ps1` / `profile-capture.ps1`: PerfView 4.0.2 uses wine when detected; otherwise skip with notice (no silent Windows-exe launch).
**Verification:** wine present/absent simulation; short campaign through wine; `dev.ps1 lint` PASS.
**Dependencies:** T1.
**Files:** `tools/dev-lib/{_common,fuzz-campaign,profile,profile-capture}.ps1`.
**Scope:** M.

## T3: Clean needles and catalog notes
**Acceptance:**
- [ ] `clean.ps1` hard-exclusion needles include `libfuzzer-dotnet-debian`, `libfuzzer-dotnet-ubuntu`, wine artifacts; Windows engine needle retained.
**Verification:** `dev.ps1 clean -List -Target fuzz` read-only; grep needles; no engine deleted.
**Dependencies:** T1.
**Files:** `tools/dev-lib/clean.ps1`.
**Scope:** S.

## T4: Docs/spec sync and version bump
**Acceptance:**
- [ ] `docs/development/dev-commands.md`, `justfile`, `docs/references.md`, `.opencode/instructions/references.md`, `docs/make_plan_for_plan.md`, `docs/changelog.md`, `AGENTS.md` updated.
- [ ] `Directory.Build.props` version 0.1.31; three help forms hash-identical; `just --list` 36 recipes.
**Verification:** hash-compare help; doc links resolve; `git diff --check`.
**Dependencies:** T1–T3.
**Files:** docs listed above, `Directory.Build.props`, `justfile`.
**Scope:** M.

## T5: Final verification and rig smoke
**Acceptance:**
- [ ] Build 0 warnings/0 errors; tests 644 green; `dev.ps1 lint` PASS; `fuzz-repro -All` 5/5; `agent-env` key parity unchanged.
- [ ] Local commits pushed; rig `git pull --ff-only origin master`; `just fuzz` completes with NO FINDINGS.
- [ ] `todo.md` status synced; working tree clean.
**Verification:** commands in plan §Verification; results recorded here.
**Dependencies:** T4.
**Files:** `docs/project-prompts/0.1.31/todo.md` (status only).
**Scope:** M.

## Checkpoint: Engine and fallback (after T2)
- [ ] Platform engine selected; wine fallback proven; lint clean.

## Checkpoint: Docs and version (after T4)
- [ ] Help forms identical; docs/version consistent; one commit per task.

## Checkpoint: Complete (after T5)
- [ ] All acceptance criteria met; rig `just fuzz` green; `git diff --check` clean.
