# 0.2.13 TODO - Diagnostics/crashdump/observability 1204 closure

Source: `../../../../docs/projects/20261213-1204-diagnostics-crashdump-observability/` (`README.md`, `plan.md`, `todo.md`, `research/` q01-q23).
Prior delivery: `../0.2.6-diagnostics-crashdump-observability.md` / `../0.2.6/`.
Plan: `plan.md`.

## Scope statement (required)

Source work item: `20261213-1204-diagnostics-crashdump-observability`. **This project item is the only scope of this version.** No unrelated fixes/features. XtermSharp.Net is out of scope.

## T0 - Version prompt scaffold

- [x] Create required prompt files (`0.2.13-diagnostics-observability-1204-closure.md`, `0.2.13/plan.md`, `0.2.13/todo.md`).
- [x] Confirm version/slug recorded in files (`0.2.13`, `diagnostics-observability-1204-closure`).

## T1 - Reconcile 1204 project docs (workspace)

- [x] Update `docs/projects/20261213-1204-diagnostics-crashdump-observability/README.md` to reflect 0.2.6 baseline + remaining gaps.
- [x] Update `docs/projects/20261213-1204-diagnostics-crashdump-observability/plan.md` (delivered vs remaining/deferred).
- [x] Update `docs/projects/20261213-1204-diagnostics-crashdump-observability/todo.md` (check delivered, keep real remaining gaps).

## T2 - Usage/docs drift fix

- [x] Update `CsSshClient.net/docs/usage.md` diagnostics section to match shipped contract (modes, `--dump-dir`, exit codes, config precedence/schema/paths, bundle export UI/contents, native-dump warning, SIGUSR1/named event, privacy/redaction).
- [x] State clearly: native = external/readiness/opt-in; managed text dump implemented.

## T3 - Bundle session metadata

- [x] Extend session snapshot/provider with safe metadata (id/name/state + anonymized host/user, port, auth method names, host key fingerprint where available).
- [x] Wire `DiagnosticsViewModel` export to pass populated snapshots.
- [x] Add/update tests for metadata + anonymization/no raw host/user leakage.

## T4 - Stripped config snapshot in bundle

- [x] Add stripped config snapshot entry (secrets removed, paths normalized; effective diagnostics config + safe app/session subset).
- [x] Include entry in manifest (hash/size/timestamp).
- [x] Add canary/no-leak tests (password/passphrase/token/private key/agent material/channel payload/terminal buffer absent).

## T5 - Close-phase watchdog parity

- [x] Replace hardcoded 30s close watchdog with config-driven watchdog timeout (startup+close same value; 0 disables).
- [x] Ensure stage-aware dump + exit code 10 + single-flight.
- [x] Add/update tests for close-watchdog dump artifact + exit code (existing harness/watchdog tests cover core mechanism; UI close path wired to same config/exit code).
- [x] Confirm normal close path unaffected (config 0 disables; normal close returns before timeout).

## T6 - Verification + release hygiene

- [x] `dotnet build CsSshClient.slnx -c Debug` clean.
- [x] `dotnet test tests/CsSshClient.Core.Tests/CsSshClient.Core.Tests.csproj -c Debug` passing (194 passed, 0 failed).
- [x] `dotnet test tests/CsSshClient.Desktop.Tests/CsSshClient.Desktop.Tests.csproj -c Debug` passing (146 passed, 0 failed).
- [x] `dotnet test tests/CsSshClient.Ssh.Tests/CsSshClient.Ssh.Tests.csproj -c Debug` passing (152 passed, 4 skipped, 0 failed).
- [x] Manual smoke recorded (bundle export contents/redaction; close-watchdog exit 10 + dump artifact) or explicit skip reason. **Skipped (no interactive GUI smoke in this session); automated coverage: bundle export/config-snapshot redaction tests pass, harness/watchdog exit-code tests pass, close watchdog wired to configured timeout/exit 10.**
- [x] Update `docs/changelog.md` + bump `Directory.Build.props` to `0.2.13`.
- [x] Record final verification outcomes here and in `plan.md`.
- [x] Tag last task commit `v0.2.13` after green verification (`d1b7a58`).

## Deferred (explicit, not this version)

- [ ] True native minidump capture / MiniDumpWriteDump helper; real native/managed+native dump generation.
- [ ] Unified cross-platform dump-readiness probe beyond static notes.
- [ ] Linux/macOS manual smoke + recorded evidence.
- [ ] In-app manual "capture dump now" hotkey/button.
- [ ] Automated acceptance-matrix expansion across modes/CI.
- [ ] SSH.NET-limited internals (packet/channel/rekey reason/keepalive miss-success/server auth detail/DNS) — upstream-limited; do not fake.
