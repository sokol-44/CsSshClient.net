# Task list — 0.1.30 dev lint, agent-env and agent tool wrappers

Source: `docs/project-prompts/0.1.30-add-dev-lint-and-agent-env-tools.md`. Plan: `docs/project-prompts/0.1.30/plan.md`. Commit per task on completion. Status: T1–T11 complete (2026-11-29). Verification: `dev.ps1 lint` PASS (local + rig), 23 `.ps1` parse clean; `agent-env` 103 identical keys local/rig with no proxy/socket values; `fuzz-repro -All` 5/5; `audit` clean + stub High/Critical (exit 2, report written); conformance 76/76 report-only, ANSI-free; offline RigProbe profile assertion, live `rig -Scenario agent` 3/3 and key+agent+IdentitiesOnly 2/2; build 0 warnings/0 errors; tests 644 (Core 87 / Ssh 105 / Terminal 373 / Desktop 79); `just --list` 36 recipes; `git diff --check` clean. Note: conformance is 76/76 today (16/76 was the 0.1.8 baseline); fuzz-repro build output goes to a log file because `dotnet build | Out-Null` can hang on orphaned MSBuild nodes.

## T1: Write version plan + task list
**Acceptance:** `docs/project-prompts/0.1.30/{plan,todo}.md` exist; decisions, risks, ordered tasks, checkpoints recorded.
**Verification:** files reread; no pre-existing plan overwritten.
**Dependencies:** none.
**Files:** `docs/project-prompts/0.1.30/plan.md`, `docs/project-prompts/0.1.30/todo.md`.
**Scope:** S.

## T2: PSScriptAnalyzer settings + lint command wiring
**Acceptance:**
- [x] `tools/psscriptanalyzer-settings.psd1` with `Severity = Error,Warning`, `ExcludeRules = PSAvoidUsingWriteHost, PSUseBOMForUnicodeEncodedFile`, per-rule *why* comments and automatic-variable review list.
- [x] `tools/dev-lib/lint.ps1` exposes `Invoke-DevLint`: `-Path` (default `tools`), `-Severity`, `-Settings`, `-List`, `-SaveTo`/`-OutputPath`, `-NoRender`; `-List` read-only/conflicts; missing module → friendly `ERROR` exit 2; no `-Fix`; `PASS lint scope=… findings=0` / `FAIL <rule> <file>:<line> <message>` + counts, exit 0/2.
- [x] `dev.ps1` `$devCommands` + dispatch + help fallback; `_common.ps1` allowed switches + conflict matrix.
**Verification:** `lint -List` read-only; lint scan with settings exits 2 on the known 40-warning baseline; redirected output has no ESC bytes; invalid `-Severity` and `-List -SaveTo` → `ERROR` exit 2.
**Dependencies:** T1.
**Files:** `tools/psscriptanalyzer-settings.psd1`, `tools/dev-lib/{lint,_common}.ps1`, `tools/dev.ps1`.
**Scope:** M.

## T3: Fix actionable lint findings in first-party scripts
**Acceptance:**
- [x] All non-suppressed findings across 22 tracked `.ps1` files fixed: `PSUseDeclaredVarsMoreThanAssignments`, `PSAvoidUsingEmptyCatchBlock`, `PSUseApprovedVerbs`, `PSUseSingularNouns` (safe renames), reviewed `PSAvoidAssignmentToAutomaticVariable` sites; each changed branch/function carries a *why* comment.
- [x] `WriteHost` sites and no-BOM convention unchanged; no behavior change to dispatch/switch names/exit codes/report formats.
**Verification:** `dev.ps1 lint` (with settings) → `PASS lint scope=tools findings=0`, exit 0; `Invoke-ScriptAnalyzer -Path tools -Recurse -Severity Error,Warning -Settings tools/psscriptanalyzer-settings.psd1` → 0 findings (raw scan still reports the 2 intentionally suppressed patterns); 23 `.ps1` parse clean (22 baseline + new lint module); smoke `dev.ps1 -Help` and `dev.ps1 clean -List`.
**Dependencies:** T2.
**Files:** `tools/dev.ps1`, `tools/dev-lib/*.ps1`, `tools/hooks/Normalize-LineEndings.ps1`.
**Scope:** M.

## T4: `dev.ps1 agent-env`
**Acceptance:**
- [x] `tools/dev-lib/agent-env.ps1` exposes `Invoke-DevAgentEnv`: `-Format keyvalue|json`, `-SaveTo`/`-OutputPath`, `-NoRender`, `-List` (catalog + redaction policy; conflicts with run switches); zero side effects (no build/campaign/install/git writes).
- [x] Sections `repo`, `paths`, `toolchain`, `env`, `config`, `baseline`, `versions`, `notes` per spec §2; identical key names on Windows/Linux; `absent` for missing exes, `unknown` for unverifiable values; proxy/`SSH_AUTH_SOCK`/credential values never emitted.
- [x] `dev.ps1` dispatcher/help/validation wiring; `### agent-env` docs section.
**Verification:** default and `-Format json` parse and share keys; `grep` of output has no raw proxy/socket values; `-List` creates no artifacts; run on `pwshdotnet@192.168.0.12` produces the same keys with `absent`/`unknown` where applicable.
**Dependencies:** T2.
**Files:** `tools/dev-lib/{agent-env,_common}.ps1`, `tools/dev.ps1`, `docs/development/dev-commands.md`.
**Scope:** L.

## T5: `fuzz-repro -All`
**Acceptance:**
- [x] `fuzz-repro.ps1` gains `-All` (conflicts with `-Target`/`-InputFile`) replaying 5 committed seeds in order (terminal/plain, cli/basic, json/empty-obj, agent/sign-ok, sshconfig/host-block) via existing `-Target/-InputFile` path; `REPLAY target=<t> seed=<path> exit=<code>` per case + aggregate; exit 0 all pass / 2 any fail.
- [x] `_common.ps1` validation entries; docs Switches/Examples; `just fuzz-repro-all` recipe.
**Verification:** `dev.ps1 fuzz -Target ...` replay path still works; `fuzz-repro -All -Target terminal` → `ERROR` exit 2; full `-All` with committed seeds prints 5 REPLAY lines + aggregate.
**Dependencies:** T2.
**Files:** `tools/dev-lib/{fuzz-repro,_common}.ps1`, `tools/dev.ps1`, `docs/development/dev-commands.md`, `justfile`.
**Scope:** M.

## T6: `dev.ps1 audit` wrapper
**Acceptance:**
- [x] `tools/dev-lib/audit-wrapper.ps1` exposes `Invoke-DevAudit`: runs `tools/dev-lib/audit.ps1` via `Invoke-PwshFile` with explicit `-ReportDir` default `tools/.analysis/runs/<stamp>-audit/`; `-SaveTo`/`-OutputPath` writes `audit-for-agent.md` from captured stdout even when the child exits 1 (High/Critical mapped to wrapper exit 2); `-NoRender`, `-List` read-only conflicting with run switches.
**Verification:** clean run exit 0 + report present; stub High/Critical child → wrapper exit 2 AND report written; stale `docs/prompt/0.1.12` never used; `-List` no artifacts.
**Dependencies:** T2.
**Files:** `tools/dev-lib/{audit-wrapper,_common}.ps1`, `tools/dev.ps1`, `docs/development/dev-commands.md`, `justfile`.
**Scope:** M.

## T7: `dev.ps1 conformance` wrapper
**Acceptance:**
- [x] `tools/dev-lib/conformance.ps1` exposes `Invoke-DevConformance`: `dotnet run --project tools/XtermEscapeSequenceRunner -c <Config>` (no runner args); `-Config Debug|Release` (default Debug), `-Filter` output-only, `-Strict` (coverage != 100% or `error`/`crash:` lines → exit 2; default report-only), `-SaveTo`/`-OutputPath` dated `conformance-for-agent.md`, `-NoRender`, `-List` (fixture count/baseline/source). Strip ANSI; `not implemented` rows never fail.
**Verification:** default run exit 0 with ANSI-stripped `coverage: 16/76`; `-Strict` on baseline → exit 2; `-Filter` changes only printed lines; `-List` no run.
**Dependencies:** T2.
**Files:** `tools/dev-lib/{conformance,_common}.ps1`, `tools/dev.ps1`, `docs/development/dev-commands.md`, `justfile`.
**Scope:** M.

## T8: RigProbe named auth options + offline assertion
**Acceptance:**
- [x] `tools/RigProbe/Program.cs` parses `--key <path>` (repeatable), `--agent <none|system|path>`, `--identities-only` while keeping `args[0]` as case-insensitive scenario filter; effective values reach `Profile`/`KeyAuth`; agent-specific scenarios unchanged; no secret values logged.
- [x] Offline check proves explicit key + agent mode reach `SessionProfile` (no rig needed).
**Verification:** `dotnet run --project tools/RigProbe -c Debug -- key -ListProbe` (offline profile assertion) passes; old `dotnet run --project tools/RigProbe -- key` form still filters by `args[0]`; `dotnet build` 0 warnings.
**Dependencies:** none.
**Files:** `tools/RigProbe/Program.cs`, offline check in `tools/RigProbe/` or `tests/` as appropriate.
**Scope:** M.

## T9: `dev.ps1 rig` wrapper
**Acceptance:**
- [x] `tools/dev-lib/rig.ps1` exposes `Invoke-DevRig`: `-Scenario <substring>`, `-Config Debug|Release`, `-DebugLevel 0|1|2|3` (child-only `RIG_DEBUG`), `-IdentityFile <path[]>` (repeatable, maps `--key`), `-IdentityAgent none|system|<path>` (maps `--agent`), `-IdentitiesOnly` (requires `-IdentityFile`), `-SaveTo`/`-OutputPath` dated `rig-for-agent.md` (scenarios, PASS/FAIL, exit, endpoint, effective auth mode — no passphrase/`SSH_AUTH_SOCK`), `-NoRender`, `-List` (39 names, env knobs, endpoint, baseline; no connection). Explicit missing key → `ERROR` exit 2; default missing key → existing skip; unreachable rig → friendly `ERROR` exit 2; no auto-retry.
**Verification:** `-List` no connection; conflict/missing-key errors exit 2 without `Exception:`; `rig -Scenario key -IdentityFile <path> -IdentityAgent system -IdentitiesOnly` reaches RigProbe CLI; live `rig -Scenario agent` via the existing rig (3 scenarios); report redaction grep clean.
**Dependencies:** T8.
**Files:** `tools/dev-lib/{rig,_common}.ps1`, `tools/dev.ps1`, `docs/development/dev-commands.md`, `justfile`.
**Scope:** L.

## T10: Docs/config wiring
**Acceptance:**
- [x] `dev-commands.md`: command table rows (`lint`, `agent-env`, `audit`, `conformance`, `rig`), full Switches rows/conflicts, `###` help sections with synopsis/purpose-commented examples/timings/agent paths/gotchas; help extraction keys collision-free.
- [x] `justfile`: recipes `lint`, `lint-list`, `agent-env`, `fuzz-repro-all`, `audit`, `conformance`, `rig` (+ `-List` variants) with `help=""` branching and docs pointers; all three help forms identical.
- [x] `AGENTS.md`, `docs/changelog.md`, `docs/references.md`, `docs/usage.md`, `docs/development/dev-linux.md`, `.serena/memories/` updated; `docs/exes-env.md` untouched.
**Verification:** hash-compare `just <cmd> help` / `just help <cmd>` / `dev.ps1 <cmd> help`; `just --list`; doc links resolve.
**Dependencies:** T2–T9.
**Files:** `docs/development/dev-commands.md`, `justfile`, `AGENTS.md`, `docs/{changelog,references,usage}.md`, `docs/development/dev-linux.md`, `.serena/memories/*`.
**Scope:** L.

## T11: Final verification and wrap-up
**Acceptance:** spec §7 all green: lint scan/parse/help/errors, agent-env keyvalue+JSON+redaction, `fuzz-repro -All`, audit/conformance/rig `-List`, offline RigProbe assertion, optional live rig, build 0 warnings, full suite green, `git diff --check`.
**Verification:** `dotnet build CsSshClient.slnx -c Debug`; `dotnet test CsSshClient.slnx --no-build`; `dev.ps1 lint`; remote smoke via `pwshdotnet@192.168.0.12` (agent-only SSH, remote pwsh); `just --list`; `git diff --check`.
**Dependencies:** T10.
**Files:** none (verification); memory/doc updates only if new findings appear.
**Scope:** S.

## Checkpoint: Lint foundation (after T3)
- [x] Clean lint scan with settings (23 `.ps1` incl. new module), no behavior drift.

## Checkpoint: Gatherer and replay (after T5)
- [x] `agent-env` redaction/JSON parity (103 keys, local + rig) and `fuzz-repro -All` (5/5) verified.

## Checkpoint: Wrappers and RigProbe (after T9)
- [x] Audit/conformance/rig wrappers and named auth options verified; live rig agent 3/3 and key 2/2 PASS.

## Checkpoint: Complete (after T11)
- [x] All acceptance criteria met; build 0 warnings, tests 644 green, `git diff --check` clean.
