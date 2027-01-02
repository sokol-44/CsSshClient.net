# 0.2.41 Plan - SonarQube findings remediation

## Source work item

- SonarQube Cloud project `sokol-44_CsSshClient.net`, branch `master`, report snapshot read 2027-01-02 via local `sonar.exe` 1.15.0 at commit `5e5f3f5089877a633c9992219641306277f0bef7` (post-`v0.2.40`).
- Snapshot/details: `docs/project-prompts/0.2.41/sonar-report-2027-01-02.md`.

## Scope (mandatory)

- **This source work item is the only scope of this version (no unrelated fixes/features).**
- Fix the problems reported by SonarQube for `CsSshClient.net`: all 21 non-INFO issues (2 BLOCKER, 15 MAJOR, 4 MINOR vulnerability) plus the targeted high-signal external Roslyn INFO findings listed below.
- CsSshClient.net only. No feature work, dependency upgrades, or analyzer package changes.

## Overview

The first CI-backed SonarCloud analysis after 0.2.40 passes the quality gate, but reports 21 actionable non-INFO issues plus 3829 external Roslyn INFO diagnostics. Most INFO issues are style/formatting noise from existing analyzers, but a small subset flags real reliability/security risks (dropped `ValueTask`, undisposed objects, ignored native return values, sync-over-async waits, `async void`, blocking calls, culture-sensitive parsing, regex DoS). This version fixes all non-INFO findings and the high-signal analyzer subset, while keeping the bulk INFO style baseline unchanged and documented.

Baseline metrics: gate OK; 3850 total issues (3835 code smells, 11 bugs, 4 vulnerabilities, 0 hotspots); coverage 68.5% overall / 71.0% line / 62.0% branch; 512 tests passed / 1 skipped; 8428 ncloc.

## Scope boundary for external Roslyn INFO findings

**In scope (targeted high-signal rules):**

- `CA2012` (2): unconsumed `ValueTask` in `SshTerminalTransportAdapter.cs:42`, `MainWindowViewModel.cs:200`.
- `CA1001` (3): disposable ownership in `ProxyJumpConnector.cs:24` (`SshJumpForward._port`), `SshAgentClient.cs:246` (`BlobWriter._buffer`), `TerminalViewModel.cs:16` (`_reconnectCts`).
- `CA1806` (1): ignored `MessageBoxW` return value in `ConsoleAttachment.cs:109`.
- `MA0009` (3) + `SYSLIB1045` (4): regex ReDoS/compile-time generation (same 4 regexes as `S6444`).
- `VSTHRD002` (12): synchronous waits in `App.axaml.cs:116`, `ShutdownAsyncTests.cs:34`, `HostKeyDecisionHelper.cs:38,60`, `AgentConnection.cs:99,147,148,149,180`, `AuthenticationPromptBridge.cs:56`, `PromptPasswordAuthenticationMethod.cs:51`, `SshNetSession.cs:863`.
- `VSTHRD100` (6): `async void` event handlers in `QuickConnectView.axaml.cs:32,54,144`, `AboutWindow.axaml.cs:35,46`, `DiagnosticsWindow.axaml.cs:85`.
- `VSTHRD103` / `MA0042` (9 / 8): blocking calls in production (`FileTransferService.cs:518`, `TerminalViewModel.cs:523`) and tests (`FileTransferViewModelTests.cs:264,307`, `FileTransferServiceTests.cs:106`, `AgentAuthIntegrationTests.cs:313,318`, `SshChecklistGapTests.cs:132`, `KnownHostsVerifierTests.cs:178`, `JsonSessionStorageTests.cs:122`).
- `MA0011` (8): culture-sensitive parse/format in `SshConfigParser.cs:67`, `DiagnosticsConfigLoader.cs:153,154`, `DumpDiagnostics.cs:53`, `ManagedThreadDumper.cs:19,42,48`, `DiagnosticsBootstrap.cs:31`.
- `MA0224` / `MA0225` (4 / 4): `JsonSerializerOptions` nullability/required-member settings in `DiagnosticBundleService.cs:314`, `DiagnosticsConfigLoader.cs:235`, `SessionExportService.cs:13`, `JsonSessionStorage.cs:23`.
- `MA0158` (1): `System.Threading.Lock` in `SshNetSession.cs:28`.
- `MA0031` (1): `ProxyJumpSpec.cs:164`.
- `MA0036` (1): static class `Program.cs:16`.

**Out of scope (retained INFO baseline):** the bulk style/formatting/performance-suggestion rules (`MA0211`, `VSTHRD111`, `MA0219`, `MA0001`, `MA0217`, `MA0003`, `MA0076`, `MA0148`, `MA0177`, `MA0004`, `MA0007`, `MA0181`, `MA0154`, `MA0214`, `MA0006`, `MVVMTK0042`, `CA1305`, `MA0048`, `MA0045`, `MA0040`, `IDE0028`, `MA0174`, `MA0002`, `MA0032`, `MA0149`, `MA0127`, `MA0167`, `MA0051`, `CA1848`, `MA0089`, `MA0191`, `VSTHRD202`, `MA0046`, `VSTHRD003`, `RCS1201`, etc.). They stay visible in SonarCloud as accepted INFO debt; no mass edit or analyzer suppression change in this version.

## Architecture / risk notes

- **Sonar native findings:**
  - `S2437`: remove the zero term in the `MessageBoxFlags` constant expression; value stays `MB_ICONINFORMATION | MB_SETFOREGROUND`.
  - `S2699`: make `UpdateUnknownId_NoThrow` assert observable no-throw behavior (e.g. `Record.Exception` + `Assert.Null`, or assert registry state after updates); do not delete the test.
  - `S2583`: `SessionFactory.Create` always creates `SshNetSession`, which implements `IFileTransferSessionFactory`; remove the always-true conditional and unreachable null fallback, update the stale 0.1.35 comment, keep `SessionBundle.FileTransfer` nullable for test fakes constructed via `SessionBundle` directly.
  - `S6966`/`MA0042`/`VSTHRD103`: await `CancelAsync()` in async disposal paths (`FileTransferService.DisposeAsync`, `TerminalViewModel.DisposeAsync`) and await `IAsyncRelayCommand.ExecuteAsync(...)` in async view code (`QuickConnectView` key handler and delete flow). Check `ExecuteAsync` semantics vs `Execute` for generated relay commands; preserve `e.Handled` ordering. Update blocking test calls to async equivalents (`await ...Async`, xUnit `CancellationToken` where applicable) without changing test intent.
  - `S8949`/`MA0040`: pass the owning cancellation token where cancellation is intended and semantics allow it (e.g. `DumpAndExitService` `Task.Run(ConsumeAsync, _cts.Token)`, wait operations during connect/reconnect), and use explicit `CancellationToken.None` (with comment) where passing a token would break teardown or where the operation intentionally must finish (notably `FileTransferService.DisposeAsync` `_gate.WaitAsync` after `_lifetime.CancelAsync()`, and SSH teardown waits that must be bounded by timeout not by an already-cancelled read token). Verify no `OperationCanceledException` regressions in existing teardown/timeout tests; add focused tests if needed.
- **Regex vulnerability (`S6444`, `MA0009`, `SYSLIB1045`):**
  - Convert the 4 static regexes in `DumpAndExitService` (`PipePathPattern`, `SecretAssignmentPattern`, `UrlUserInfoPattern`) and `DiagnosticBundleService` (`UrlUserInfoRegex`) to `[GeneratedRegex(..., RegexOptions..., matchTimeoutMilliseconds)]` on partial classes (or equivalent timeout-bounded regex), so compilation and timeout are both satisfied. Keep redaction behavior identical; verify with existing redaction tests and add timeout/behavior test if missing.
- **External analyzer fixes:**
  - `CA2012`: consume/observe `ValueTask` results. For sync transport `Send` and sync `OnReturnToForm`, convert to a helper that awaits/observes exceptions (or logs faults) instead of dropping the `ValueTask`; do not introduce silent unobserved exceptions or blocking calls.
  - `CA1001`: make ownership explicit. `SshJumpForward`: implement disposal/ownership consistent with SSH.NET forward lifecycle (client owns added forwarded port; either implement `IDisposable` and dispose/stop correctly or remove disposable field ownership via documented pattern). `BlobWriter`: avoid undisposed `MemoryStream` (use `ArrayBufferWriter<byte>` or implement `IDisposable` and dispose in `using`). `TerminalViewModel`: ensure `_reconnectCts` is disposed deterministically in `DisposeAsync` and replaced/cleared correctly across reconnect cycles; keep `DisposeAsync` idempotent and cancellation-safe.
  - `CA1806`: check/log the `MessageBoxW` result in best-effort help fallback (never block the help path).
  - `VSTHRD002`: eliminate sync waits in production paths where possible (make async or use `ConfigureAwait(false)` with awaited call chain; where a synchronous API contract must remain, use `JoinableTaskFactory` or document/suppress with justification and verify no UI-thread deadlock). Update the test sync wait if straightforward.
  - `VSTHRD100`: wrap `async void` event handlers in top-level try/catch (log/route diagnostics, never crash the process) without swallowing cancellation unexpectedly; keep UI behavior.
  - `MA0011`: use `CultureInfo.InvariantCulture` for config parse and diagnostic formatting.
  - `MA0224`/`MA0225`: enable `RespectNullableAnnotations`/`RespectRequiredConstructorParameters` on the 4 `JsonSerializerOptions` instances after verifying existing persisted JSON round-trips and tests still pass; if a specific serializer intentionally accepts legacy JSON, document/suppress that site instead of changing behavior.
  - Easy analyzer quick wins: `MA0158` (`Lock`), `MA0031` (`Skip(1).Any()`), `MA0036` (static class).

## Phased tasks

- **T1 - Version prompt setup**: create `docs/project-prompts/0.2.41-sonar-findings-remediation.md`, `docs/project-prompts/0.2.41/plan.md`, `docs/project-prompts/0.2.41/todo.md`, `implementation-questions-choices.md`, and `sonar-report-2027-01-02.md`; record scope, decisions, and baseline.
- **T2 - Sonar native BLOCKER/MAJOR fixes**: fix `S2437`, `S2699`, `S2583`, `S6966` and `S8949` across the listed files with explicit token semantics and tests.
- **T3 - Regex vulnerability hardening**: fix `S6444`, `MA0009`, `SYSLIB1045` with timeout-bounded `GeneratedRegex` and regression tests for redaction.
- **T4 - External analyzer async/disposal/correctness fixes**: fix `CA2012`, `CA1001`, `CA1806`, `VSTHRD002`, `VSTHRD100`, `VSTHRD103`/`MA0042`, `MA0158`, `MA0031`, `MA0036` with tests.
- **T5 - External analyzer culture/JSON hardening**: fix `MA0011` and evaluate/fix `MA0224`/`MA0225` with round-trip/parse tests.
- **T6 - Verification, docs, version bump + tag**: run full local verification; push; verify GitHub Actions + SonarCloud analysis; record outcomes; update `Directory.Build.props` to `0.2.41`, `docs/changelog.md`, `AGENTS.md`; tag `v0.2.41` on final task commit.

## Verification commands

Run from `CsSshClient.net/`:

```powershell
dotnet build CsSshClient.slnx -c Debug
dotnet test CsSshClient.slnx --no-build
dotnet format CsSshClient.slnx --verify-no-changes --verbosity diagnostic
pwsh -NoProfile -File tools/dev.ps1 check
```

SonarCloud verification after pushing commits (CI `sonar-analysis` job re-analyzes `master`):

```powershell
sonar quality-gate status --format json
sonar list issues -p sokol-44_CsSshClient.net --format json --page-size 500
sonar api get "/api/issues/search?componentKeys=sokol-44_CsSshClient.net&resolved=false&ps=1&facets=rules,severities,types"
```

Acceptance: quality gate `OK`/PASSED; zero OPEN issues with severity != INFO; zero OPEN issues for targeted rules `external_roslyn:CA2012,CA1001,CA1806,MA0009,SYSLIB1045,VSTHRD002,VSTHRD100,VSTHRD103,MA0042,MA0011,MA0224,MA0225,MA0158,MA0031,MA0036`; local build/test/format/dev checks green.

## Dependencies / handoff

- Local `sonar.exe` 1.15.0 authenticated against SonarQube Cloud org `sokol-44` (keychain); `.sonar-config.json` is local/gitignored.
- CI `sonar-analysis` job in `.github/workflows/ci.yml` already uploads coverage/TRX and waits on quality gate (0.2.40); no workflow changes expected unless issue recheck reveals a pipeline bug.
- Current commit baseline: `5e5f3f5` (tag `v0.2.40`).
- Full findings evidence lives in `docs/project-prompts/0.2.41/sonar-report-2027-01-02.md` so the version folder is self-contained.

## Outcome / source references

- Status: complete (T1-T6 done; tag `v0.2.41` on final task commit `016622d`).
- Baseline report: `docs/project-prompts/0.2.41/sonar-report-2027-01-02.md`.
- SonarCloud project: `sokol-44_CsSshClient.net`.
- Commits:
  - T1: `ff8f0ab` version docs and baseline.
  - T2: `39ce658` Sonar native BLOCKER/MAJOR fixes.
  - T3: `65cf979` timeout-bounded `GeneratedRegex` redaction.
  - T4: `4a5bd71` external analyzer async/disposal/correctness fixes.
  - T5: `470cc11` external analyzer culture/JSON hardening.
  - T6: `e2611c2` coverage tests for remediation paths; `b2c3de1` isolate debug-only managed thread test; `b4aeea7` assert about-link handler outcome; `016622d` bump version to 0.2.41 and finalize docs/verification (tagged `v0.2.41`).
- Local verification (2027-01-02, from `CsSshClient.net/`):
  - `dotnet build CsSshClient.slnx -c Debug`: PASS (0 warnings, 0 errors).
  - `dotnet test CsSshClient.slnx --no-build`: PASS (Core 203, Desktop 168, Ssh 153 passed/4 skipped Unix-only, 0 failed).
  - `dotnet format CsSshClient.slnx --verify-no-changes --verbosity diagnostic`: PASS (0 of 173 files formatted).
  - `pwsh -NoProfile -File tools/dev.ps1 check`: PASS (verdict PASS, exit 0; lint/build/format/analyze/quality-report/test/check-skipped-tests all 0; run `tools\.analysis\runs\20270102-131934-check`).
- Live CI/Sonar verification (2027-01-02): GitHub Actions runs `53295747680` on `b4aeea7` and `53296828278` on `016622d` green for 3-OS `Build & Test` and `sonar-analysis`. `sonar quality-gate status` = OK for `sokol-44_CsSshClient.net` `master`. Total OPEN issues 3810, all INFO CODE_SMELL (0 BLOCKER/CRITICAL/MAJOR/MINOR; 0 BUG/VULNERABILITY); zero OPEN for targeted external rules `CA2012,CA1001,CA1806,MA0009,SYSLIB1045,VSTHRD002,VSTHRD100,VSTHRD103,MA0042,MA0011,MA0224,MA0225,MA0158,MA0031,MA0036` (`MA0040` retains 20 INFO per scope). Coverage 71.9 overall / line 74.3 / branch 65.6; new coverage 86.9 / line 87.3 / branch 83.3; tests 528, skipped 1, failures 0, errors 0.
- Decisions/fixes: all 21 non-INFO findings resolved; targeted external rules resolved; `BlobWriter` uses `ArrayBufferWriter<byte>`, reconnect CTS disposed in `TerminalViewModel.DisposeAsync`, `TabItemViewModel` is async-disposable, `SshJumpForward` has justified `CA1001` suppression, regexes use 500 ms timeout, JSON options enable nullable/required flags, and local coverage tests covered the new code paths needed to keep the quality gate green.
