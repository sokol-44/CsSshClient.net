# Task list — 0.1.31 Linux toolchain + fuzz engine

Source: `docs/project-prompts/0.1.31-linux-toolchain-and-fuzz-engine.md`. Plan: `docs/project-prompts/0.1.31/plan.md`. Commit per task on completion. Status: prep + T1–T6 complete (2026-11-30). Verification: build 0 warnings/0 errors; tests 644 (Core 87 / Ssh 105 / Terminal 373 / Desktop 79); `dev.ps1 lint` PASS; `fuzz -List` 5 targets; local sshconfig 2 s campaign exit 0 / NO FINDINGS; `fuzz-repro -All` 5/5; `agent-env` 103 identical keys local/rig (proxy/socket redacted); `clean fuzz -List` read-only; `just --list` 36 recipes; wine detection simulated present/absent/invalid = True/False/False; rig `just fuzz` (20261130-063713-terminal) native Debian engine → `libFuzzer exit=0`, NO FINDINGS, 133466 runs in 61 s; `git diff --check` clean. No product/UI/test changes.

## Prep: spec, plan, task list
**Acceptance:** spec file saved by user; `plan.md` + this file exist; decisions, risks, ordered tasks and checkpoints recorded.
**Verification:** files reread; no pre-existing 0.1.31 plan overwritten.
**Dependencies:** none.
**Files:** `docs/project-prompts/0.1.31-linux-toolchain-and-fuzz-engine.md`, `docs/project-prompts/0.1.31/{plan,todo}.md`.
**Scope:** S.

## T1: Platform-select libFuzzer engine
**Acceptance:**
- [x] `tools/fuzz-config.json`: `engine.exe` replaced by `engine.platforms` map (`windows.exe=libfuzzer-dotnet-windows.exe`, `linux.exe=libfuzzer-dotnet-debian`), same pinned release `v2025.05.02.0904`.
- [x] `tools/dev-lib/fuzz-campaign.ps1`: resolves engine by `RuntimeInformation.IsOSPlatform`, downloads the selected asset, logs resolved engine, sets executable bit on Linux, explicit error on missing engine/launch failure. No CLI switch change.
**Verification:** `dev.ps1 fuzz -List`; short local campaign (sshconfig, 2 s) → `libFuzzer exit=0`, NO FINDINGS; `git diff --check`.
**Dependencies:** prep.
**Files:** `tools/fuzz-config.json`, `tools/dev-lib/fuzz-campaign.ps1`.
**Scope:** M.

## T2: Dynamic wine detection and fallback
**Acceptance:**
- [x] `tools/dev-lib/_common.ps1`: `Test-WineAvailable` = `Get-Command wine` + `wine --version` matches `^wine-\d`, cached per process; no hardcoded path.
- [x] `fuzz-campaign.ps1`: falls back to Windows engine via wine only when Linux asset missing/unavailable and wine detected; otherwise explicit unsupported-on-Linux notice.
- [x] `profile.ps1` / `profile-capture.ps1`: PerfView 4.0.2 uses wine when detected; otherwise skip with notice (no silent Windows-exe launch).
**Verification:** wine present/absent/invalid simulation → True/False/False; `dev.ps1 lint` PASS. Full wine campaign path remains a documented To Do (native Linux asset works; no need to force fallback).
**Dependencies:** T1.
**Files:** `tools/dev-lib/{_common,fuzz-campaign,profile,profile-capture}.ps1`.
**Scope:** M.

## T3: Clean needles and catalog notes
**Acceptance:**
- [x] `clean.ps1` hard-exclusion needles include `libfuzzer-dotnet-debian`, `libfuzzer-dotnet-ubuntu`, wine artifacts; Windows engine needle retained.
**Verification:** `dev.ps1 clean fuzz -List` read-only; grep needles; no engine deleted.
**Dependencies:** T1.
**Files:** `tools/dev-lib/clean.ps1`.
**Scope:** S.

## T4: Docs/spec sync and version bump
**Acceptance:**
- [x] `docs/development/dev-commands.md`, `justfile`, `docs/references.md`, `.opencode/instructions/references.md`, `docs/make_plan_for_plan.md`, `docs/changelog.md`, `AGENTS.md` updated.
- [x] `Directory.Build.props` version 0.1.31; `just --list` 36 recipes; `fuzz help` contains engine-selection section. (`just` echoes its command line; comparing after stripping that line yields identical help text.)
**Verification:** hash-compare help; doc links resolve; `git diff --check`.
**Dependencies:** T1–T3.
**Files:** docs listed above, `Directory.Build.props`, `justfile`.
**Scope:** M.

## T5: Final verification and rig smoke
**Acceptance:**
- [x] Build 0 warnings/0 errors; tests 644 green; `dev.ps1 lint` PASS; `fuzz-repro -All` 5/5; `agent-env` 103 identical keys local/rig.
- [x] Local commits pushed; rig `git pull --ff-only origin master` to `2c90cab`; `just fuzz` completes with NO FINDINGS (`libFuzzer exit=0`, run `20261130-063713-terminal`).
- [x] `todo.md` status synced; working tree clean after final commit.
**Verification:** commands in plan §Verification; initial smoke found `execlp() failed` (fixed in T6), rerun green.
**Dependencies:** T4 (+ T6 fix).
**Files:** `docs/project-prompts/0.1.31/todo.md` (status only).
**Scope:** M.

## T6: Resolve platform driver apphost in campaign and replay
**Acceptance:**
- [x] `fuzz-campaign.ps1` resolves `CsSshClient.Fuzz.exe` (Windows) or extensionless
  `CsSshClient.Fuzz` (Linux) before passing `--target_path`; `fuzz-repro.ps1` uses
  the same fallback. No product/test changes.
**Verification:** local `fuzz-repro -All` 5/5; rig `just fuzz` → NO FINDINGS; `dev.ps1 lint` PASS.
**Dependencies:** T5 initial smoke (found Linux `execlp() failed`).
**Files:** `tools/dev-lib/{fuzz-campaign,fuzz-repro}.ps1`, docs status notes.
**Scope:** S.

## Checkpoint: Engine and fallback (after T2)
- [x] Platform engine selected; wine detection proven; lint clean.

## Checkpoint: Docs and version (after T4)
- [x] Help text consistent after stripping `just`'s echoed command line; docs/version consistent; one commit per task.

## Checkpoint: Complete (after T5 + T6)
- [x] All acceptance criteria met; rig `just fuzz` green (native Debian engine, exit 0); `git diff --check` clean.
## To Do (not in this increment)
- [ ] Force the wine fallback path end-to-end (hide the Linux engine asset on a host where wine is present) and record the result; native Linux asset is the normal path and was verified.
- [ ] Native Linux PerfView binary does not exist (Windows-only release); wine detection covers it, otherwise `dotnet-trace`/SpeedScope is the supported path.
