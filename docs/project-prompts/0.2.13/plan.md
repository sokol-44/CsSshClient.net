# 0.2.13 Plan - Diagnostics/crashdump/observability 1204 closure

Version: CsSshClient.net 0.2.13 (diagnostics/observability closure slice; no SSH protocol feature expansion).
Current shipped version at plan time: 0.2.12 (`Directory.Build.props`).
Source work item: `../../../../docs/projects/20261213-1204-diagnostics-crashdump-observability/` (`README.md`, `plan.md`, `todo.md`, `research/` q01-q23).
Prior delivery: `../0.2.6-diagnostics-crashdump-observability.md` + `../0.2.6/` (baseline shipped).

## Scope statement (required)

Source work item: `20261213-1204-diagnostics-crashdump-observability`. **This project item is the only scope of this version.** No unrelated fixes/features. XtermSharp.Net is out of scope.

## Goal

Close the highest-ROI remaining 1204 gaps after 0.2.6: reconcile project status/docs, fix usage-doc drift, make diagnostic bundles carry useful safe metadata + stripped config snapshot, and make close-phase watchdog behavior match the configured contract.

## Non-goals / deferred (explicit)

- True native minidump capture / `MiniDumpWriteDump` helper or real native/managed+native dump generation.
- Unified cross-platform dump-readiness probe beyond static notes.
- Linux/macOS manual smoke / recorded evidence.
- In-app manual "capture dump now" hotkey/button.
- Automated acceptance-matrix expansion across modes/CI.
- SSH.NET-limited internals (packet/channel/rekey reason/keepalive miss-success/server auth detail/DNS) — upstream-limited; do not fake.

## Architecture / risk notes

- Existing surfaces to reuse: `DebugLog`, `SessionDiagnosticsRegistry`, `CrashReport`/`CrashDiagnostics`, `DumpAndExitService`, `RuntimeStage`, `DumpDiagnostics`, `ManagedThreadDumper` (Debug), `DiagnosticBundleService`, `DiagnosticsConfig`/`DiagnosticsConfigLoader`/`DiagnosticsReadiness`/`DiagnosticsRetention`, `TraceLogBridge`, Desktop `DiagnosticsWindow`/`DiagnosticsViewModel`, `tools-config*.json`, `tools/dev.ps1`.
- Privacy risk (highest): bundle/config snapshot must not leak secrets. Mitigate with allowlist/strip + re-sanitize + canary tests.
- Shutdown risk: close watchdog touches app exit path. Mitigate by reusing single-flight dump trigger, bounded waits, and config-driven disable (`0`).
- Scope risk: do not implement native minidump capture while touching watchdog/bundle code.

## Phased tasks / checkpoints

### T0 - Version prompt scaffold
- [ ] Create required prompt files (`0.2.13-diagnostics-observability-1204-closure.md`, `0.2.13/plan.md`, `0.2.13/todo.md`). Confirm version/slug.
- Checkpoint: files exist and state scope/source.

### T1 - Reconcile 1204 project docs (workspace)
- [ ] Update `docs/projects/20261213-1204-diagnostics-crashdump-observability/README.md` status/summary to reflect 0.2.6 baseline + remaining gaps.
- [ ] Update `docs/projects/20261213-1204-diagnostics-crashdump-observability/plan.md` with delivered-vs-remaining table/status.
- [ ] Update `docs/projects/20261213-1204-diagnostics-crashdump-observability/todo.md` to check delivered items and keep only real remaining/deferred gaps.
- Checkpoint: 1204 project no longer reads as "not implemented" wholesale.

### T2 - Usage/docs drift fix
- [ ] Update `CsSshClient.net/docs/usage.md` diagnostics section for actual contract: modes (`off|managed|native|managed+native`), `--dump-dir`, exit codes 10/11, config precedence/schema/paths, bundle export UI/contents, native-dump opt-in warning, SIGUSR1/named event, privacy/redaction.
- [ ] State clearly: native mode is external/readiness + opt-in; managed text dump is implemented.
- Checkpoint: docs match code/tests.

### T3 - Bundle session metadata
- [ ] Extend session diagnostics snapshot/provider to include safe metadata available from existing session state (id, name, state, anonymized host/user, port, auth method names, host key fingerprint where available).
- [ ] Wire `DiagnosticsViewModel` export to pass populated snapshots.
- [ ] Keep anonymization/redaction by default; do not add secret-bearing fields.
- [ ] Add/update tests for metadata presence + anonymization/no raw host/user leakage.
- Checkpoint: exported `snapshot.json` contains useful session metadata safely.

### T4 - Stripped config snapshot in bundle
- [ ] Add `config-snapshot.json` (or equivalent named entry) with secrets stripped and paths normalized.
- [ ] Include effective diagnostics config and safe app/session config subset only.
- [ ] Include entry in manifest with hash/size/timestamp.
- [ ] Add canary/no-leak tests (password/passphrase/token/private key/agent material/channel payload/terminal buffer absent).
- Checkpoint: bundle includes safe config snapshot; tests prove redaction.

### T5 - Close-phase watchdog parity
- [ ] Replace hardcoded 30s close watchdog in `MainWindow.axaml.cs` with config-driven watchdog timeout (same value semantics; 0 disables).
- [ ] Ensure startup+close phases are covered by configured timeout contract; keep stage-aware reason labels.
- [ ] Preserve single-flight dump/exit behavior (`DumpAndExitService`); exit code 10 on watchdog timeout.
- [ ] Add/update tests (harness/child-process/Desktop as feasible) for close-watchdog dump artifact + exit code.
- Checkpoint: configured timeout governs close watchdog; normal close unaffected.

### T6 - Verification + release hygiene
- [ ] Run required build/tests; fix failures; rerun until green.
- [ ] Update `docs/changelog.md` and bump `Directory.Build.props` to `0.2.13`.
- [ ] Record verification commands/outcomes in this plan/todo.
- [ ] Tag last task commit `v0.2.13` after green verification (required by workspace/repo discipline).

## Verification commands

```powershell
dotnet build CsSshClient.slnx -c Debug
dotnet test tests/CsSshClient.Core.Tests/CsSshClient.Core.Tests.csproj -c Debug
dotnet test tests/CsSshClient.Desktop.Tests/CsSshClient.Desktop.Tests.csproj -c Debug
dotnet test tests/CsSshClient.Ssh.Tests/CsSshClient.Ssh.Tests.csproj -c Debug
```

Manual smoke (record): Diagnostics UI export bundle; inspect zip for manifest/snapshot/config-snapshot/logs/dumps + redaction; force close-watchdog timeout path and confirm exit code 10 + dump artifact.

## Dependencies / handoff

- Depends on 0.2.6 baseline already in codebase.
- No XtermSharp.Net dependency.
- Workspace 1204 docs live at repo root (`docs/projects/...`) and must be reconciled as part of this version's scope.

## Outcome / source refs

- Outcome: complete (T0-T6). Version 0.2.13 bumped, tests/build green, tag pending on final task commit.
- Verification (2026-12-21, local, Windows): dotnet build CsSshClient.slnx -c Debug PASS (0 warnings, 0 errors). dotnet test tests/CsSshClient.Core.Tests/CsSshClient.Core.Tests.csproj -c Debug PASS (194 passed). dotnet test tests/CsSshClient.Ssh.Tests/CsSshClient.Ssh.Tests.csproj -c Debug PASS (152 passed, 4 skipped). dotnet test tests/CsSshClient.Desktop.Tests/CsSshClient.Desktop.Tests.csproj -c Debug PASS (146 passed). Manual GUI smoke skipped (no interactive session); automated bundle/harness/watchdog coverage present.
- Source refs: `docs/projects/20261213-1204-diagnostics-crashdump-observability/README.md`, `plan.md`, `todo.md`, `research/questions-index.md`; `CsSshClient.net/docs/project-prompts/0.2.6-diagnostics-crashdump-observability.md`.
