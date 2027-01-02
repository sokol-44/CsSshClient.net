# 0.2.41 Todo - SonarQube findings remediation

## Source work item

- SonarQube Cloud report for `sokol-44_CsSshClient.net` on `master`, read 2027-01-02 at commit `5e5f3f5089877a633c9992219641306277f0bef7` (post-`v0.2.40`).
- Snapshot: `docs/project-prompts/0.2.41/sonar-report-2027-01-02.md`.

## Scope (mandatory)

- **This source work item is the only scope of this version (no unrelated fixes/features).**
- CsSshClient.net only. Fix all 21 non-INFO Sonar findings + targeted high-signal external Roslyn findings. No bulk style INFO fixes, no features, no dependency/analyzer package changes.

## Tasks

- [x] T1 - Version prompt setup: create `docs/project-prompts/0.2.41-sonar-findings-remediation.md`, `docs/project-prompts/0.2.41/plan.md`, `docs/project-prompts/0.2.41/todo.md`, `implementation-questions-choices.md`, and `sonar-report-2027-01-02.md`; record scope/decisions/baseline.
- [x] T2 - Sonar native BLOCKER/MAJOR fixes: fix `S2437` (`ConsoleAttachment.cs:25`), `S2699` (`SessionDiagnosticsRegistryTests.cs:63`), `S2583` (`SessionFactory.cs:87`), `S6966` (`FileTransferService.cs:518`, `TerminalViewModel.cs:523`, `QuickConnectView.axaml.cs:72,100`), `S8949` (10 sites: `SshNetSession.cs:1079,1084,1150`; `TerminalViewModel.cs:253,260,295,305`; `DumpAndExitService.cs:96,99`; `FileTransferService.cs:519`) with explicit token semantics and tests.
- [x] T3 - Regex vulnerability hardening: fix `S6444` + `MA0009` + `SYSLIB1045` for `DumpAndExitService.cs:423,425,428` and `DiagnosticBundleService.cs:316` using timeout-bounded `GeneratedRegex`; verify redaction behavior/tests.
- [x] T4 - External analyzer async/disposal/correctness fixes: fix `CA2012` (`SshTerminalTransportAdapter.cs:42`, `MainWindowViewModel.cs:200`), `CA1001` (`ProxyJumpConnector.cs:24`, `SshAgentClient.cs:246`, `TerminalViewModel.cs:16`), `CA1806` (`ConsoleAttachment.cs:109`), `VSTHRD002` (12 sites), `VSTHRD100` (6 view handlers), `VSTHRD103`/`MA0042` (9/8 sites), `MA0158` (`SshNetSession.cs:28`), `MA0031` (`ProxyJumpSpec.cs:164`), `MA0036` (`Program.cs:16`); add/adjust tests.
- [x] T5 - External analyzer culture/JSON hardening: fix `MA0011` (`SshConfigParser.cs:67`, `DiagnosticsConfigLoader.cs:153,154`, `DumpDiagnostics.cs:53`, `ManagedThreadDumper.cs:19,42,48`, `DiagnosticsBootstrap.cs:31`); evaluate and fix/document `MA0224`/`MA0225` on the 4 `JsonSerializerOptions` instances (`DiagnosticBundleService.cs:314`, `DiagnosticsConfigLoader.cs:235`, `SessionExportService.cs:13`, `JsonSessionStorage.cs:23`); verify JSON round-trip tests.
- [x] T6 - Verification/docs/version bump/tag: run local verification; push commits; wait for GitHub Actions `sonar-analysis` re-run; verify SonarCloud gate OK, zero non-INFO OPEN issues, and zero OPEN issues for targeted external rules; update `Directory.Build.props` to `0.2.41`, `docs/changelog.md`, `AGENTS.md`; record evidence in plan/todo; create lightweight tag `v0.2.41` on final task commit.

## Verification

- [x] `dotnet build CsSshClient.slnx -c Debug` - PASS (2027-01-02, 0 warnings, 0 errors)
- [x] `dotnet test CsSshClient.slnx --no-build` - PASS (2027-01-02, Core 203, Desktop 168, Ssh 153 passed/4 skipped Unix-only, 0 failed)
- [x] `dotnet format CsSshClient.slnx --verify-no-changes --verbosity diagnostic` - PASS (2027-01-02, 0 of 173 files formatted)
- [x] `pwsh -NoProfile -File tools/dev.ps1 check` - PASS (2027-01-02, verdict PASS, all steps 0, run `tools\.analysis\runs\20270102-131934-check`)
- [x] GitHub Actions CI (`build-test` + `sonar-analysis`) green after push - runs `53295747680` on `b4aeea7` and `53296828278` on `016622d` green (all jobs success)
- [x] SonarCloud recheck: `sonar quality-gate status --format json` = OK/PASSED; zero OPEN issues with severity != INFO; zero OPEN issues for targeted external rules - OK; 3810 INFO CODE_SMELL only; 0 non-INFO; targeted external rules 0 OPEN; new coverage 86.9% (line 87.3 / branch 83.3), overall coverage 71.9 / line 74.3 / branch 65.6; tests 528, skipped 1, failures/errors 0
- [x] Tag `v0.2.41` created on final task commit `016622d`

## Outcome

- Status: complete (T1-T6 done; tag `v0.2.41` on final task commit `016622d`).
- Commits: `ff8f0ab` (T1 docs), `39ce658` (T2 native findings), `65cf979` (T3 regex hardening), `4a5bd71` (T4 external analyzer fixes), `470cc11` (T5 culture/JSON), `e2611c2` (T6 coverage tests), `b2c3de1` (T6 debug-only test isolation), `b4aeea7` (T6 about-link assertion), `016622d` (T6 version bump/docs, tag `v0.2.41`).
- Baseline: 3850 issues (2 BLOCKER, 15 MAJOR, 4 MINOR vulnerability, 3829 external INFO), gate OK, coverage 68.5%.
- Final: 3810 issues all INFO CODE_SMELL, 0 non-INFO; targeted external rules 0 OPEN; gate OK; new coverage 86.9%; coverage 71.9 overall / line 74.3 / branch 65.6; tests 528, skipped 1, failures/errors 0. `MA0040` retains 20 INFO per scope.
