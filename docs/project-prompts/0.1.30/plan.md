# Implementation Plan: dev lint, agent-env and agent tool wrappers

Source spec: `docs/project-prompts/0.1.30-add-dev-lint-and-agent-env-tools.md`

## Overview
Dev-tooling/docs-only increment. Expose PSScriptAnalyzer as `dev.ps1 lint` (settings file with justified suppressions + agent report) and fix actionable findings in every first-party `.ps1`; add read-only cross-platform `dev.ps1 agent-env` (slim key:value default, `-Format json`, redaction); port `repro-all.ps1` as `fuzz-repro -All`; wire `audit`, `conformance`, `rig` into `dev.ps1` with `rig` key/agent auth options (RigProbe source extension, dev-tool only). No product code, no new campaigns, no secrets in reports. Live validation uses `pwshdotnet@192.168.0.12` (remote pwsh 7.7.0, agent-only SSH) for cross-platform checks; RigProbe's own 39 scenarios still connect as `testbash`.

## Architecture decisions
- Thin dispatcher stays: `tools/dev.ps1` params + `$devCommands` + switch dispatch + `_common.ps1` data-driven allowed switches/conflicts; new modules `tools/dev-lib/{lint,agent-env,audit-wrapper,conformance,rig}.ps1` follow `Invoke-Dev<Cmd>` naming. `audit.ps1` remains the standalone script invoked through `Invoke-PwshFile`, not converted to a function module.
- Lint policy: never `-Fix` in the gate. `tools/psscriptanalyzer-settings.psd1` suppresses only intentional patterns (`PSAvoidUsingWriteHost` = deliberate plain/agent output; `PSUseBOMForUnicodeEncodedFile` = `.gitattributes` UTF-8 no-BOM/CRLF convention). Actionable findings (undeclared vars, empty catch, unapproved verbs/nouns, per-site automatic-variable assignments) get targeted manual fixes with *why* comments; no behavior/switch/exit-code/report-format changes.
- `agent-env` has zero side effects: no builds, no campaigns, no installs, no git writes; derives versions/config from `docs/exes-env.md` and JSON manifests; emits identical key names on Windows/Linux with `absent`/`unknown` for unverifiable values; never emits raw `*_PROXY`, `SSH_AUTH_SOCK` or credential values.
- `fuzz-repro -All` reuses `tools/dev-lib/fuzz-repro.ps1 -Target/-InputFile` sequentially (5 committed seeds, fixed order); conflicts with `-Target`/`-InputFile`; aggregate exit 0/2; no new driver or instrumentation path.
- Wrappers share one contract: `-List` read-only and conflicting with run switches, `-SaveTo`/`-OutputPath` consolidated `*-for-agent.md` via `Write-Report`, `-NoRender` plain on redirected stdout, friendly `ERROR` + help hint exit 2 (no `Exception:`), agent paths under gitignored `tools/.analysis/runs/<stamp>-<cmd>/`. `conformance -Filter` is output-only (runner has no args); `rig` is manual-only (live sshd, mutates remote state) and never an automated gate.
- RigProbe extension is backward compatible: `args[0]` remains the case-insensitive scenario filter; new named `--key <path>` (repeatable), `--agent <none|system|path>`, `--identities-only` feed a single effective auth config into `Profile`/`KeyAuth`; agent-specific scenarios keep their own `SSH_AUTH_SOCK` semantics; no secret values logged; profile assertion check runs without the rig.
- Help single source remains `docs/development/dev-commands.md` (heading extraction in `_common.ps1`); every new command gets a `### <key>` section inside `## Examples`, a row in the command table and Switches table (conflict column), matching `just` recipes and `help=""` branching. All three help forms stay identical.
- Verification: `lint` clean scan, parse-clean 22 `.ps1`, `agent-env` keyvalue/JSON parity + redaction check, `fuzz-repro -All` 5 replays, `audit -List`/`conformance -List`/`rig -List` read-only, offline RigProbe profile assertion, optional live agent scenarios, build 0 warnings, full suite green, `git diff --check`. One commit per `Tx`.

## Task list

### Phase 1: Lint foundation
- [x] T1: write version plan + task list (`docs/project-prompts/0.1.30/`).
- [x] T2: add `tools/psscriptanalyzer-settings.psd1` and wire `dev.ps1 lint` (module, dispatcher, validation/help).
- [x] T3: fix actionable PSScriptAnalyzer findings in the 22 baseline first-party `.ps1` files (23 including the new lint module); keep intentional patterns suppressed.

### Checkpoint: Lint foundation
- [x] `dev.ps1 lint` reports `PASS lint scope=tools findings=0` with settings; `-List` read-only; 23 `.ps1` parse clean; no BOM added.

### Phase 2: Gatherer and replay
- [x] T4: add `dev.ps1 agent-env` (module, validation/help, docs section, redaction and JSON parity).
- [x] T5: add `fuzz-repro -All` (5-seed replay, conflict validation, docs + just recipe).

### Checkpoint: Gatherer and replay
- [x] `agent-env` default/JSON emit same keys with no secrets and no side effects; `fuzz-repro -All` prints 5 REPLAY lines + aggregate, exit 0.

### Phase 3: Wrappers and RigProbe
- [x] T6: add `dev.ps1 audit` wrapper (standalone script via `Invoke-PwshFile`, report-on-failure, docs + just).
- [x] T7: add `dev.ps1 conformance` wrapper (ANSI strip, coverage line, `-Strict`, output-only `-Filter`, docs + just).
- [x] T8: extend `tools/RigProbe/Program.cs` with `--key`/`--agent`/`--identities-only` and add an offline profile assertion check.
- [x] T9: add `dev.ps1 rig` wrapper (scenario/debug/auth switches, dated report, friendly errors, docs + just).

### Checkpoint: Wrappers and RigProbe
- [x] `audit -List` and `conformance -List` side-effect free; conformance default exit 0 with `coverage: 76/76` line (16/76 was the 0.1.8 baseline); RigProbe profile assertion green offline; `rig -List` shows 39 names with no connection.

### Phase 4: Wiring and verification
- [x] T10: finish docs/config wiring (full command/Switches tables, all `###` help sections, agent-facing paths, just recipes, AGENTS/changelog/references/dev-linux/memory updates).
- [x] T11: final verification incl. `pwshdotnet@192.168.0.12` cross-platform smoke, build, tests, `git diff --check`.

### Checkpoint: Complete
- [x] All acceptance criteria met; build 0 warnings, tests 644 green; ready for review.

## Risks and mitigations
| Risk | Impact | Mitigation |
|------|--------|------------|
| Suppression policy hides real defects | Med | Suppress only 2 documented patterns with per-rule *why* comments; manual review of every other finding; `-List` shows active/suppressed rules |
| Targeted `.ps1` fixes change command behavior | High | Fix declarations/catch/verbs only; no switch names, dispatch, exit codes or report formats touched; smoke all documented commands after T3 |
| `agent-env` leaks proxy/agent values | High | Redact by construction (names + `set|unset`; values only for allowlisted non-sensitive `DOTNET_*`); grep reports for raw values |
| RigProbe named options break `args[0]` filter | Med | Keep `args[0]` as scenario substring; parse only tokens beginning `--`; offline assertion covers old and new invocation forms |
| Rig wrapper leaks passphrases / `SSH_AUTH_SOCK` | High | No password option; report writes key paths + agent mode only; agent scenarios keep their own socket handling |
| Remote clone on `pwshdotnet` diverges from local HEAD | Med | Treat rig as read-only probe host; copy only the module files under test; never overwrite user knowledge files (`docs/exes-env.md`, memory) |
| CRLF drift / `git diff --check` failures | Low | `.gitattributes` + pre-commit hook; run `git diff --check` before every commit |

## Open questions
All spec questions resolved by the research gate and user-approved decisions (lint = new command with settings + targeted fixes; agent-env slim key:value + JSON; temp tools = `fuzz-repro -All` only; wrappers `audit`/`conformance`/`rig` added; `rig` gains key/agent options; no downgrades of any tool version). Remote clone path on the rig is `~/git/LightSshClient` (memory said `~/git/CsSshClient`); verified 2026-11-29 — no action needed, only probe paths in T11.
