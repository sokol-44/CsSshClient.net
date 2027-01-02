# SonarQube Cloud report snapshot - 2027-01-02

## Source

- Project: `sokol-44_CsSshClient.net`
- Branch: `master`
- Repository commit at read time: `5e5f3f5089877a633c9992219641306277f0bef7` (`docs(0.2.40): record v0.2.40 tag`)
- Read with local SonarQube CLI `sonar.exe` 1.15.0 (`sonar quality-gate status`, `sonar list issues`, `sonar api get "/api/issues/search"`, `sonar api get "/api/measures/component"`).

## Quality gate and measures

- Quality gate: `OK` (SONARQUBE CLOUD `PASSED`).
- Ratings: reliability `3.0` (C), security `2.0` (B), maintainability `1.0` (A), security review `1.0` (A).
- Issues: total `3850` (`3835` code smells, `11` bugs, `4` vulnerabilities, `0` security hotspots).
- Severity: `2` BLOCKER, `15` MAJOR, `4` MINOR, `0` CRITICAL, `3829` INFO.
- Coverage: `68.5%` overall, `71.0%` line, `62.0%` branch.
- Tests: `512` passed, `1` skipped, `0` failures, `0` errors.
- Size: `8428` ncloc; duplicated lines `0.0%`; technical debt (`sqale_index`) `35`.

## Non-INFO issues (21 total)

### Blockers (2)

| Rule | Type | File | Line | Message |
| --- | --- | --- | ---: | --- |
| csharpsquid:S2437 | CODE_SMELL | `src/CsSshClient.Desktop/Services/ConsoleAttachment.cs` | 25 | Remove this unnecessary bit operation. |
| csharpsquid:S2699 | CODE_SMELL | `tests/CsSshClient.Core.Tests/SessionDiagnosticsRegistryTests.cs` | 63 | Add at least one assertion to this test case. |

`S2437` is the `0x00000000 | 0x00000040 | 0x00010000` constant expression.
`S2699` is `UpdateUnknownId_NoThrow`, which calls registry methods without an assertion.

### Major (15)

| Rule | Type | File | Line | Message |
| --- | --- | --- | ---: | --- |
| csharpsquid:S2583 | BUG | `src/CsSshClient.Desktop/Services/SessionFactory.cs` | 87 | Change this condition so that it does not always evaluate to 'True'. Some code paths are unreachable. |
| csharpsquid:S6966 | CODE_SMELL | `src/CsSshClient.Ssh/FileTransferService.cs` | 518 | Await CancelAsync instead. |
| csharpsquid:S6966 | CODE_SMELL | `src/CsSshClient.Desktop/ViewModels/TerminalViewModel.cs` | 523 | Await CancelAsync instead. |
| csharpsquid:S6966 | CODE_SMELL | `src/CsSshClient.Desktop/Views/QuickConnectView.axaml.cs` | 72 | Await ExecuteAsync instead. |
| csharpsquid:S6966 | CODE_SMELL | `src/CsSshClient.Desktop/Views/QuickConnectView.axaml.cs` | 100 | Await ExecuteAsync instead. |
| csharpsquid:S8949 | BUG | `src/CsSshClient.Ssh/SshNetSession.cs` | 1079 | Pass the 'this._readCts.Token' to this method to allow cancellation of the operation, or use 'CancellationToken.None' to opt out explicitly. |
| csharpsquid:S8949 | BUG | `src/CsSshClient.Ssh/SshNetSession.cs` | 1084 | Pass the 'this._readCts.Token' to this method to allow cancellation of the operation, or use 'CancellationToken.None' to opt out explicitly. |
| csharpsquid:S8949 | BUG | `src/CsSshClient.Ssh/SshNetSession.cs` | 1150 | Pass the 'this._readCts.Token' to this method to allow cancellation of the operation, or use 'CancellationToken.None' to opt out explicitly. |
| csharpsquid:S8949 | BUG | `src/CsSshClient.Desktop/ViewModels/TerminalViewModel.cs` | 253 | Pass the 'this._reconnectCts.Token' to this method to allow cancellation of the operation, or use 'CancellationToken.None' to opt out explicitly. |
| csharpsquid:S8949 | BUG | `src/CsSshClient.Desktop/ViewModels/TerminalViewModel.cs` | 260 | Pass the 'this._reconnectCts.Token' to this method to allow cancellation of the operation, or use 'CancellationToken.None' to opt out explicitly. |
| csharpsquid:S8949 | BUG | `src/CsSshClient.Desktop/ViewModels/TerminalViewModel.cs` | 295 | Pass the 'this._reconnectCts.Token' to this method to allow cancellation of the operation, or use 'CancellationToken.None' to opt out explicitly. |
| csharpsquid:S8949 | BUG | `src/CsSshClient.Desktop/ViewModels/TerminalViewModel.cs` | 305 | Pass the 'this._reconnectCts.Token' to this method to allow cancellation of the operation, or use 'CancellationToken.None' to opt out explicitly. |
| csharpsquid:S8949 | BUG | `src/CsSshClient.Core/Services/DumpAndExitService.cs` | 96 | Pass the 'this._cts.Token' to this method to allow cancellation of the operation, or use 'CancellationToken.None' to opt out explicitly. |
| csharpsquid:S8949 | BUG | `src/CsSshClient.Core/Services/DumpAndExitService.cs` | 99 | Pass the 'this._cts.Token' to this method to allow cancellation of the operation, or use 'CancellationToken.None' to opt out explicitly. |
| csharpsquid:S8949 | BUG | `src/CsSshClient.Ssh/FileTransferService.cs` | 519 | Pass the 'this._lifetime.Token' to this method to allow cancellation of the operation, or use 'CancellationToken.None' to opt out explicitly. |

`S2583` is the `session is IFileTransferSessionFactory factory` ternary in `SessionFactory.Create`; `session` is always `SshNetSession`, which implements the interface, so the null branch is unreachable.
`S6966` / `S8949` overlap with `MA0042` / `MA0040` from the external Roslyn analyzers below.

### Vulnerabilities (4, MINOR)

| Rule | Type | File | Line | Message |
| --- | --- | --- | ---: | --- |
| csharpsquid:S6444 | VULNERABILITY | `src/CsSshClient.Core/Services/DiagnosticBundleService.cs` | 316 | Pass a timeout to limit the execution time. |
| csharpsquid:S6444 | VULNERABILITY | `src/CsSshClient.Core/Services/DumpAndExitService.cs` | 423 | Pass a timeout to limit the execution time. |
| csharpsquid:S6444 | VULNERABILITY | `src/CsSshClient.Core/Services/DumpAndExitService.cs` | 425 | Pass a timeout to limit the execution time. |
| csharpsquid:S6444 | VULNERABILITY | `src/CsSshClient.Core/Services/DumpAndExitService.cs` | 428 | Pass a timeout to limit the execution time. |

These are the four static regex instances also flagged by `MA0009` (ReDoS) and `SYSLIB1045` (use `GeneratedRegexAttribute`):
`PipePathPattern`, `SecretAssignmentPattern`, `UrlUserInfoPattern` in `DumpAndExitService` and `UrlUserInfoRegex` in `DiagnosticBundleService`.

## External Roslyn INFO baseline (3829 total)

All remaining issues are `INFO` diagnostics imported from the repo's Roslyn analyzers (Roslynator, Meziantou, Microsoft.VisualStudio.Threading, .NET analyzers, MVVM Toolkit). They do not currently fail the quality gate, but some indicate real reliability/security risk.

### Highest-volume rules (retained style/formatting baseline unless separately chosen)

| Rule | Count | Rule | Count |
| --- | ---: | --- | ---: |
| external_roslyn:MA0211 | 1270 | external_roslyn:MA0219 | 213 |
| external_roslyn:VSTHRD111 | 395 | external_roslyn:MA0001 | 205 |
| external_roslyn:MA0217 | 196 | external_roslyn:MA0003 | 174 |
| external_roslyn:MA0076 | 132 | external_roslyn:MA0148 | 120 |
| external_roslyn:MA0177 | 115 | external_roslyn:MA0004 | 88 |
| external_roslyn:MA0007 | 85 | external_roslyn:MA0181 | 81 |
| external_roslyn:MA0154 | 73 | external_roslyn:MA0214 | 66 |
| external_roslyn:MA0006 | 63 | external_roslyn:MVVMTK0042 | 51 |
| external_roslyn:CA1305 | 43 | external_roslyn:MA0048 | 40 |
| external_roslyn:MA0045 | 37 | external_roslyn:MA0040 | 29 |
| external_roslyn:IDE0028 | 26 | external_roslyn:MA0174 | 24 |
| external_roslyn:MA0002 | 22 | external_roslyn:MA0032 | 22 |
| external_roslyn:MA0149 | 21 | external_roslyn:MA0127 | 17 |
| external_roslyn:MA0167 | 14 | external_roslyn:MA0051 | 14 |
| external_roslyn:CA1848 | 12 | external_roslyn:MA0089 | 11 |
| external_roslyn:MA0191 | 10 | external_roslyn:VSTHRD202 | 10 |

### Targeted high-signal external findings for 0.2.41

| Rule | Count | Files/lines |
| --- | ---: | --- |
| CA2012 | 2 | `src/CsSshClient.Desktop/Services/SshTerminalTransportAdapter.cs:42`; `src/CsSshClient.Desktop/ViewModels/MainWindowViewModel.cs:200` (unconsumed `ValueTask`) |
| CA1001 | 3 | `src/CsSshClient.Ssh/ProxyJumpConnector.cs:24` (`SshJumpForward._port`); `src/CsSshClient.Ssh/Agent/SshAgentClient.cs:246` (`BlobWriter._buffer`); `src/CsSshClient.Desktop/ViewModels/TerminalViewModel.cs:16` (`_reconnectCts`) |
| CA1806 | 1 | `src/CsSshClient.Desktop/Services/ConsoleAttachment.cs:109` (`MessageBoxW` return value ignored) |
| MA0009 | 3 | `DiagnosticBundleService.cs:316`; `DumpAndExitService.cs:425,428` (regex ReDoS) |
| SYSLIB1045 | 4 | `DiagnosticBundleService.cs:316`; `DumpAndExitService.cs:423,425,428` (use `GeneratedRegexAttribute`) |
| VSTHRD002 | 12 | `src/CsSshClient.Desktop/App.axaml.cs:116`; `tests/CsSshClient.Desktop.Tests/ShutdownAsyncTests.cs:34`; `src/CsSshClient.Ssh/HostKeyDecisionHelper.cs:38,60`; `src/CsSshClient.Ssh/Agent/AgentConnection.cs:99,147,148,149,180`; `src/CsSshClient.Ssh/AuthenticationPromptBridge.cs:56`; `src/CsSshClient.Ssh/PromptPasswordAuthenticationMethod.cs:51`; `src/CsSshClient.Ssh/SshNetSession.cs:863` (sync waits may deadlock) |
| VSTHRD100 | 6 | `QuickConnectView.axaml.cs:32,54,144`; `AboutWindow.axaml.cs:35,46`; `DiagnosticsWindow.axaml.cs:85` (`async void` event handlers) |
| VSTHRD103 / MA0042 | 9 / 8 | Production: `FileTransferService.cs:518`; `TerminalViewModel.cs:523`. Tests: `FileTransferViewModelTests.cs:264,307`; `FileTransferServiceTests.cs:106`; `AgentAuthIntegrationTests.cs:313,318`; `SshChecklistGapTests.cs:132`; `KnownHostsVerifierTests.cs:178`; `JsonSessionStorageTests.cs:122` (blocking `Cancel`/`Write`/`Connect`/`WriteAllText`) |
| MA0011 | 8 | `SshConfigParser.cs:67`; `DiagnosticsConfigLoader.cs:153,154`; `DumpDiagnostics.cs:53`; `ManagedThreadDumper.cs:19,42,48`; `DiagnosticsBootstrap.cs:31` (culture-sensitive parse/format) |
| MA0224 / MA0225 | 4 / 4 | `DiagnosticBundleService.cs:314`; `DiagnosticsConfigLoader.cs:235`; `SessionExportService.cs:13`; `JsonSessionStorage.cs:23` (`JsonSerializerOptions` nullable/required handling) |
| MA0158 | 1 | `src/CsSshClient.Ssh/SshNetSession.cs:28` (use `System.Threading.Lock`) |
| MA0031 | 1 | `src/CsSshClient.Core/Models/ProxyJumpSpec.cs:164` (`Skip(1).Any()`) |
| MA0036 | 1 | `src/CsSshClient.Desktop/Program.cs:16` (make class static) |

### Retained/deferred INFO baseline

The bulk style/formatting rules (`MA0211`, `VSTHRD111`, `MA0219`, `MA0001`, `MA0217`, `MA0003`, `MA0076`, `MA0148`, `MA0177`, `MA0004`, `MA0007`, `MA0181`, etc.) are not individually fixed in 0.2.41. They stay visible in SonarCloud as accepted INFO debt; changing analyzer baselines/suppressions is a separate decision.
