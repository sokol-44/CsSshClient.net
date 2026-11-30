# Implementation Plan: 0.1.31 Linux toolchain + fuzz engine

Source spec: `docs/project-prompts/0.1.31-linux-toolchain-and-fuzz-engine.md`. Version: 0.1.31 (patch over 0.1.30). Dev-tooling/docs only; no product/UI/test behavior change.

## Overview
Fix `pwshdotnet@192.168.0.12` Linux `just fuzz` failure. Root cause: pinned Windows PE engine (`libfuzzer-dotnet-windows.exe`) launched on Linux; `fuzz-campaign.ps1` run step throws, `fuzz.ps1` writes a FINDINGS report with count 0. Select the platform-native engine from config, add dynamic wine detection as a fallback for Windows-only binaries, update clean needles and docs, then verify locally and on the rig.

## Architecture decisions
- Engine asset map in `tools/fuzz-config.json`, keyed by `windows`/`linux`, keeps the pinned release `v2025.05.02.0904` and `sharpfuzz_version`; no new CLI switch, auto-detect via `RuntimeInformation.IsOSPlatform`.
- Linux primary asset `libfuzzer-dotnet-debian`; `libfuzzer-dotnet-ubuntu` retained as the glibc sibling for non-Debian hosts, not auto-selected. Windows asset is the wine-fallback candidate only when dynamic detection passes.
- Wine availability is a runtime check (`Get-Command wine` + `wine --version` matching `^wine-\d`), cached per process. No hardcoded wine path; no silent Windows-PE launch on Linux.
- Managed `dotnet tool install -g` family stays cross-platform; PerfView 4.0.2 remains Windows-only with wine fallback / explicit unsupported notice.
- One commit per task; commit immediately on completion.

## Task list
### T1: Platform-select libFuzzer engine
- Acceptance: config has platform asset map; campaign script resolves by OS, downloads the selected asset into gitignored `tools/.fuzz/`, sets +x on Linux, launches with explicit failure diagnostics.
- Verification: `dev.ps1 fuzz -List`; short campaign locally; config validation errors are friendly; `git diff --check`.

### T2: Dynamic wine detection and fallback
- Acceptance: `Test-WineAvailable` helper in `_common.ps1`; campaign can fall back to the Windows engine through wine only when detected; PerfView invocation skips with an unsupported notice when wine is absent; no hardcoded wine path.
- Verification: simulate wine present/absent; campaign starts via wine with Linux asset hidden; absent wine yields notice, not a PE launch; `dev.ps1 lint` PASS.

### T3: Clean needles and recipe notes
- Acceptance: `clean.ps1` excludes new engine assets and wine artifacts; no unintended deletion of pinned engines.
- Verification: `clean -List -Target fuzz` dry-run; verify needles via grep.

### T4: Docs/spec sync and version bump
- Acceptance: `dev-commands.md` help source, `justfile`, `references.md`, `.opencode/instructions/references.md`, `docs/make_plan_for_plan.md`, `docs/changelog.md`, `AGENTS.md`, `Directory.Build.props` updated; help forms identical; plan/todo status synced.
- Verification: `just --list`; hash-compare three help forms; `git diff --check`.

### T5: Final verification and rig smoke
- Acceptance: build 0 warnings; 644 tests green; lint/repro/agent-env unchanged; rig `just fuzz` completes with NO FINDINGS; commits pushed and rig pulled.
- Verification: commands in §Verification below; record results in `todo.md`. Initial rig smoke found the apphost suffix bug fixed by T6.

### T6: Resolve platform driver apphost (added from T5 smoke)
- Acceptance: campaign and replay resolve `CsSshClient.Fuzz.exe` first, extensionless `CsSshClient.Fuzz` second; Linux `execlp` succeeds.
- Verification: local `fuzz-repro -All` 5/5; rig `just fuzz` NO FINDINGS; lint PASS.

## Checkpoints
- After T2: Linux engine selected; wine detection proven; lint clean.
- After T4: docs/help/version consistent; one commit per task present.
- After T5 + T6: all acceptance criteria green; rig smoke passed.

## Risks and mitigations
| Risk | Impact | Mitigation |
|---|---|---|
| Debian asset incompatible with rig distro | Medium | keep Ubuntu sibling asset documented; wine fallback when available; otherwise explicit notice. |
| Wine fallback changes argument passing | Medium | keep `$PSNativeCommandArgumentPassing = 'Windows'`; wrap launch in try/catch; replay a short campaign. |
| Stale Windows engine in `tools/.fuzz/` masks selection | High | resolve asset name from config, not from whatever file exists; log resolved engine path. |
| Linux apphost has no `.exe` suffix | High | resolve `.exe` first, extensionless fallback in campaign and replay (T6). |
| `clean -Apply` removes pinned engine | High | extend hard-exclusion needles before any apply; dry-run first. |

## Open questions (recommended action applies)
- Version bump in `Directory.Build.props` to 0.1.31: recommended yes (done in T4).
- Wine fallback for Windows engine on Linux: recommended yes, gated on dynamic check.
- New `-Platform` CLI switch: recommended no (auto-detect).

## Verification
- Local: `dotnet build CsSshClient.slnx -c Debug`; `dotnet test CsSshClient.slnx --no-build`.
- Dev tools: `dev.ps1 lint`; `dev.ps1 fuzz -List`; `dev.ps1 fuzz-repro -All`; `dev.ps1 agent-env` key parity; `just --list`.
- Rig: push commits, in `~/CsSshClient.net` run `git pull --ff-only origin master`, then `just fuzz` → clean engine launch + `libFuzzer exit=0` + NO FINDINGS.
- Wine path: hide Linux asset with wine present → campaign starts; hide wine → unsupported notice; no PE launch attempt.
- Final: `git diff --check`; working tree clean after commits.
