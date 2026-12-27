# 0.2.36 - Plan - Dev tooling consolidation + Linux parity collector refresh

## Source / scope

- **Source work item:** user request in this session (2026-12-27) to make a new version for the session's changes, based on committed `0.2.35` (`16b6df6`, tag `v0.2.35`), explicitly including:
  - the updated `tools/dev-lib/collect-linux-parity.ps1`,
  - a refresh of `tools/dev.ps1` with tool/command names sorted alphabetically in its help,
  - inclusion of the named standalone tools in `dev.ps1`,
  - moving `tools/glyph-audit.ps1`, `tools/quality-report.ps1`, and `tools/check-skipped-tests.ps1` into `tools/dev-lib/` if needed and exposing each as a `dev.ps1` tool.
- **Scope rule:** This source work item is the only scope of this version (no unrelated fixes/features).
- **Baseline:** `CsSshClient.net` HEAD `16b6df6` (`v0.2.35`), `Directory.Build.props` Version `0.2.35`; the hardened collector is currently a single uncommitted working-tree change in `tools/dev-lib/collect-linux-parity.ps1`.

## Self-contained context

Current tooling facts that drive this plan:

- `tools/dev.ps1` is a thin dispatcher: it dot-sources `tools/dev-lib/_common.ps1` and one module per command from `$devCommands`, then validates `$PSBoundParameters` through `Test-DevCommandArgument` before dispatching `Invoke-Dev<Command>`. `$script:DevAllowedSwitches` and `$script:DevConflicts` in `_common.ps1` are the per-command switch/conflict source of truth.
- Help comes from `docs/development/dev-commands.md`: `Get-CommandHelp 'general'` reads the intro + `## Command line` (up to `## Switches`); `Get-CommandHelp '<cmd>'` reads `### <cmd>` inside `## Examples`. `dev.ps1` has a terse fallback catalog when the doc/section is missing.
- `$devCommands` currently has 20 commands in historical order: `build fuzz fuzz-repro profile bench analyze format lint audit check-security conformance rig agent-env clean test install-hooks linux-parity dump-capture glyph-audit check`. The general help line in `dev.ps1`, the `Commands:` line in `dev-commands.md`, and the command table in `dev-commands.md` are not alphabetically sorted.
- `tools/glyph-audit.ps1` is a legacy standalone duplicate. `tools/dev-lib/glyph-audit.ps1` already implements `Invoke-DevGlyphAudit` and `glyph-audit` is already in `$devCommands`; however `dev-commands.md` still has a stale `### glyph-audit` section calling it "standalone script (not wired into tools/dev.ps1 dispatcher yet)".
- `tools/quality-report.ps1` (added in 0.2.34) runs `lizard` and `jscpd` report-first with `-Path`, `-CcnThreshold`, `-LengthThreshold`; active doc `docs/development/refactoring-guardrails.md` references `tools/quality-report.ps1`.
- `tools/check-skipped-tests.ps1` (added in 0.2.7) audits TRX `NotExecuted` results against `tools/skip-allowlist.json` (`-TrxPath`, `-AllowlistPath` default `Join-Path $PSScriptRoot 'skip-allowlist.json'`); active docs `docs/development/os-test-matrix.md` and version prompts reference `tools/check-skipped-tests.ps1`.
- `justfile` provides convenience recipes for most commands; `just --list` is part of the collector checklist.

## Architecture / risk notes

1. **PowerShell dot-sourcing & parameter isolation:** dev-lib command modules are dot-sourced into `dev.ps1` and must not declare their own `param()` blocks (they read `$script:DevBoundParams` and `Get-CommandHelp`); if a moved script needs its own `param`, use the existing front-end module pattern (`fuzz-repro-command.ps1`, `audit-wrapper.ps1`) or convert it into `Invoke-Dev<Command>` inside `tools/dev-lib/<command>.ps1`.
2. **Path relocation risk:** after moving `check-skipped-tests.ps1` from `tools/` to `tools/dev-lib/`, the default `-AllowlistPath` must still resolve to `tools/skip-allowlist.json` (i.e. parent of `$PSScriptRoot`), and all active doc references must be updated.
3. **Redundant `glyph-audit`:** do not overwrite the working `tools/dev-lib/glyph-audit.ps1` with the legacy standalone script; retire `tools/glyph-audit.ps1` and fix its stale help section instead.
4. **Help sorting:** sorting `$devCommands` (or sorting a dedicated catalog used by both `$devCommands` and fallback help) plus the `Commands:` line and table/sections in `dev-commands.md` keeps help alphabetical without changing dispatch behavior. Keep the `## Examples` sections discoverable by `### <command>` exact headings.
5. **Script hygiene:** new/moved dev-lib modules must pass `dev.ps1 lint` (PSScriptAnalyzer settings suppress only `PSAvoidUsingWriteHost` and `PSUseBOMForUnicodeEncodedFile`); prefer `Write-Output` over `Write-Host`, `-LiteralPath`, and CRLF / UTF-8 no-BOM line endings.
6. **Scope discipline:** no `src/` or `tests/` edits, no dependency upgrades, no gate hard-fail changes.

## Phased tasks / checkpoints

- **T1 - Baseline + version docs:** confirm `0.2.35` baseline green; create the `0.2.36` spec, `plan.md`, `todo.md`, and decision log (`implementation-questions-choices.md`).
- **T2 - Include hardened Linux parity collector:** land the session's `tools/dev-lib/collect-linux-parity.ps1` (0.2.35 inventory + UTF-16/NUL decoding, control-char stripping, application-only version probes, non-zero-exit handling, namespace-aware XML XPath, guarded JSON reads, `-LiteralPath`, credential/proxy-token redaction with `SSH_AUTH_SOCK` omitted, BOM-free output); sync active Linux docs (`dev-linux.md`, `dev-commands.md` `linux-parity` section) and collector mentions of `quality-report`.
- **T3 - Refresh `dev.ps1` help/catalog ordering:** sort command names alphabetically in `dev.ps1` help (fallback catalog / `$devCommands`), `docs/development/dev-commands.md` `Commands:` line and command table/sections; keep dispatcher/validation/help extraction working; align `justfile` descriptions where the command catalog is described.
- **T4 - Consolidate standalone tools into `dev.ps1`:** move `tools/quality-report.ps1` and `tools/check-skipped-tests.ps1` to `tools/dev-lib/` as `Invoke-DevQualityReport` / `Invoke-DevCheckSkippedTests` modules; add `dev.ps1` parameters, `$devCommands` entries, `_common.ps1` allowed switches/conflicts, `### <command>` help sections, and `justfile` recipes; retire legacy `tools/glyph-audit.ps1`, fix the stale `### glyph-audit` help section; update `docs/development/refactoring-guardrails.md`, `docs/development/os-test-matrix.md`, and active prompt references where needed.
- **T5 - Verification + version bump/changelog/tag:** bump `Directory.Build.props` to `0.2.36`, update `AGENTS.md` current state and `docs/changelog.md`, record verification outcomes in `plan.md`/`todo.md`, commit `T5`, and create lightweight tag `v0.2.36`.

Per `implementation-questions-choices.md` D5 (user-selected): `quality-report` and `check-skipped-tests` are also wired as steps in `dev.ps1 check`, with soft-fail (SKIP, exit 0) when optional tools or TRX artifacts are unavailable; real findings/skip-policy violations fail the gate.

## Verification commands (from repo root `CsSshClient.net`)

```powershell
pwsh -NoProfile -File tools/dev.ps1 lint
pwsh -NoProfile -File tools/dev.ps1
pwsh -NoProfile -File tools/dev.ps1 -List
pwsh -NoProfile -File tools/dev.ps1 glyph-audit help
pwsh -NoProfile -File tools/dev.ps1 glyph-audit -List
pwsh -NoProfile -File tools/dev.ps1 quality-report help
pwsh -NoProfile -File tools/dev.ps1 quality-report
pwsh -NoProfile -File tools/dev.ps1 check-skipped-tests help
pwsh -NoProfile -File tools/dev.ps1 check-skipped-tests -TrxPath <existing-trx>
pwsh -NoProfile -File tools/dev.ps1 linux-parity
just --list
dotnet build CsSshClient.slnx -c Debug
dotnet test CsSshClient.slnx -c Debug --no-build
dotnet format CsSshClient.slnx --verify-no-changes
pwsh -NoProfile -File tools/dev.ps1 check-security
pwsh -NoProfile -File tools/dev.ps1 check
```

Also verify: generated parity report has no NUL bytes and no BOM; synthetic `HTTPS_PROXY`/`SEMGREP_CONFIG`/`SSH_AUTH_SOCK` redaction; Windows PowerShell 5.1 direct collector invocation; moved `check-skipped-tests` resolves `tools/skip-allowlist.json` by default.

## Dependencies / handoff notes

- Task commits follow `docs/development/git-workflow.md`: template `Milestone 0.2.36 - T[X] [short comment]`, one commit per `Tx`, commit immediately when each `Tx` finishes; create tag `v0.2.36` on the last task commit after final verification is green.
- Each `Tx` must leave `dev.ps1 lint` clean and CRLF/UTF-8 no-BOM text files.
- No changes in `XtermSharp.Net` or workspace-level `docs/projects/*`.

## Outcome / source references

- Status: complete — T1-T5 committed, `Directory.Build.props` bumped to `0.2.36`, final verification green, tag `v0.2.36` created on the last task commit.
- Verification outcomes (2026-12-27): `dev.ps1 lint` PASS (0 findings); `dev.ps1` general help shows all 22 commands alphabetically; `dev.ps1 -List`, per-command help (`glyph-audit`, `quality-report`, `check-skipped-tests`), `just --list` PASS; `dev.ps1 linux-parity` PASS (UTF-8 no-BOM, 0 NUL bytes; Windows PowerShell 5.1 direct collector invocation, synthetic secret/proxy redaction verified); `dev.ps1 quality-report` PASS (SKIP when lizard/jscpd missing); `dev.ps1 check-skipped-tests` PASS on real TRX and synthetic allowlisted/untracked/missing TRX cases; `dev.ps1 check-security` PASS; `dev.ps1 check` PASS with `lint=0, build=0, format=0, analyze=0, quality-report=0, test=0, check-skipped-tests=0` (Core 200, Desktop 155, Ssh 153 passed/4 skipped Unix-only, 0 failed).
- Sources: user request in this session; `0.2.35` release (`16b6df6`, tag `v0.2.35`); `docs/development/dev-commands.md`; `docs/development/git-workflow.md`; `docs/agents/instructions/project-prompts-structure.md`.
